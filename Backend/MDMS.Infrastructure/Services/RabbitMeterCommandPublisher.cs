using System.Text;
using System.Text.Json;
using MDMS.Application;
using MDMS.Domain;
using Microsoft.Extensions.Configuration;
using RabbitMQ.Client;

namespace MDMS.Infrastructure.Services;

public sealed class RabbitMeterCommandPublisher(IConfiguration configuration) : IMeterCommandPublisher
{
    public async Task PublishAsync(Guid commandId, Guid requestId, int meterId, MeterCommandType commandType, CancellationToken ct)
    {
        var section = configuration.GetSection("RabbitMQ");
        var factory = new ConnectionFactory
        {
            HostName = section["Host"] ?? "localhost",
            Port = section.GetValue("Port", 5672),
            UserName = section["UserName"] ?? "guest",
            Password = section["Password"] ?? "guest",
            VirtualHost = section["VirtualHost"] ?? "/"
        };
        await using var connection = await factory.CreateConnectionAsync(ct);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: ct);
        var exchange = section["Exchange"] ?? "mdms.commands";
        var routingKey = section["RoutingKey"] ?? "meter.command";
        await channel.ExchangeDeclareAsync(exchange, ExchangeType.Direct, durable: true, autoDelete: false, cancellationToken: ct);
        await channel.QueueDeclareAsync(section["Queue"] ?? "mdms.meter.commands", durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);
        await channel.QueueBindAsync(section["Queue"] ?? "mdms.meter.commands", exchange, routingKey, cancellationToken: ct);
        var payload = JsonSerializer.SerializeToUtf8Bytes(new
        {
            CommandId = commandId,
            RequestId = requestId,
            MeterId = meterId,
            CommandType = commandType.ToString()
        });
        await channel.BasicPublishAsync(exchange, routingKey, false, payload, ct);
    }
}
