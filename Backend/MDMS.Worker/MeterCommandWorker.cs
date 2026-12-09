using System.Text.Json;
using MDMS.Domain;
using MDMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace MDMS.Worker;

public sealed class MeterCommandWorker(
    IConfiguration configuration,
    IServiceScopeFactory scopeFactory,
    ILogger<MeterCommandWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            if (!await db.Database.CanConnectAsync(stoppingToken))
                throw new InvalidOperationException("The MDMS Worker cannot connect to its configured PostgreSQL database.");
        }

        var section = configuration.GetSection("RabbitMQ");
        var factory = new ConnectionFactory
        {
            HostName = section["Host"] ?? "localhost",
            Port = section.GetValue("Port", 5672),
            UserName = section["UserName"] ?? "guest",
            Password = section["Password"] ?? "guest",
            VirtualHost = section["VirtualHost"] ?? "/"
        };
        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        var exchange = section["Exchange"] ?? "mdms.commands";
        var queue = section["Queue"] ?? "mdms.meter.commands";
        var routingKey = section["RoutingKey"] ?? "meter.command";
        await channel.ExchangeDeclareAsync(exchange, ExchangeType.Direct, true, false, cancellationToken: stoppingToken);
        await channel.QueueDeclareAsync(queue, true, false, false, cancellationToken: stoppingToken);
        await channel.QueueBindAsync(queue, exchange, routingKey, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, args) =>
        {
            Guid? commandId = null;
            try
            {
                var message = JsonSerializer.Deserialize<MeterCommandMessage>(args.Body.Span);
                if (message is null) throw new InvalidOperationException("Invalid command message.");
                commandId = message.CommandId;
                await ProcessAsync(message, stoppingToken);
                await channel.BasicAckAsync(args.DeliveryTag, false, stoppingToken);
            }
            catch (Exception exception)
            {
                logger.LogError(
                    "Meter command delivery {DeliveryTag} for command {CommandId} failed with {ExceptionType}; it will be retried.",
                    args.DeliveryTag, commandId, exception.GetType().Name);
                await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
                await channel.BasicNackAsync(args.DeliveryTag, false, true, stoppingToken);
            }
        };
        await channel.BasicConsumeAsync(queue, false, consumer, stoppingToken);
        await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
    }

    private async Task ProcessAsync(MeterCommandMessage message, CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var command = await db.BulkMeterCommands.Include(x => x.Meter).SingleOrDefaultAsync(x => x.Id == message.CommandId, ct);
        if (command is null)
            throw new InvalidOperationException("The command record was not found in the configured PostgreSQL database.");
        if (command.Status == MeterCommandStatus.Succeeded) return;

        command.Status = MeterCommandStatus.Processing;
        command.StartedAt ??= DateTimeOffset.UtcNow;
        command.AttemptCount++;
        await db.SaveChangesAsync(ct);

        if (command.Meter is null) throw new InvalidOperationException("The target meter no longer exists.");
        if (Enum.TryParse<MeterCommandType>(message.CommandType, true, out var type))
        {
            command.Result = type == MeterCommandType.PingMeter
                ? $"Ping succeeded for meter {command.Meter.SerialNumber}."
                : $"Latest reading: {await LatestReadingAsync(db, command.MeterId, ct):N2} kWh.";
            command.Status = MeterCommandStatus.Succeeded;
            command.CompletedAt = DateTimeOffset.UtcNow;
        }
        else
        {
            command.Status = MeterCommandStatus.Failed;
            command.Result = "Unsupported meter command.";
            command.CompletedAt = DateTimeOffset.UtcNow;
        }
        await db.SaveChangesAsync(ct);
    }

    private static async Task<decimal> LatestReadingAsync(ApplicationDbContext db, int meterId, CancellationToken ct) =>
        await db.MeterReadings.AsNoTracking().Where(x => x.MeterId == meterId)
            .OrderByDescending(x => x.ReadAt).Select(x => (decimal?)x.CumulativeKwh).FirstOrDefaultAsync(ct) ?? 0m;
}

public sealed record MeterCommandMessage(Guid CommandId, Guid RequestId, int MeterId, string CommandType);
