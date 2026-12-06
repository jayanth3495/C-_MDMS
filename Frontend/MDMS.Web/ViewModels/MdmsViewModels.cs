using System.Text.Json;

namespace MDMS.Web.ViewModels;

public sealed class PageViewModel
{
    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public string? ApiPath { get; set; }
    public JsonElement? Data { get; set; }
    public string? ErrorMessage { get; set; }
    public IReadOnlyList<ZoneOptionViewModel> Zones { get; set; } = [];
    public int? SelectedZoneId { get; set; }
    public bool ZoneSelectionRequired { get; set; }
}

public sealed record ZoneOptionViewModel(int Id, string Name);
