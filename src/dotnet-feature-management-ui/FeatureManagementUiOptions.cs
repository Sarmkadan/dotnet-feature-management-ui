namespace FeatureManagement.Ui;

/// <summary>
/// Configuration for the feature management UI middleware and services.
/// </summary>
public sealed class FeatureManagementUiOptions
{
    /// <summary>
    /// The configuration section name used when binding from <c>IConfiguration</c>.
    /// </summary>
    public const string SectionName = "FeatureManagementUi";

    /// <summary>
    /// Base path at which the UI is served. Defaults to <c>/feature-flags</c>.
    /// </summary>
    public string RoutePrefix { get; set; } = "/feature-flags";

    /// <summary>
    /// Whether toggling flags from the UI is permitted. When <c>false</c> the UI is read-only.
    /// </summary>
    public bool AllowToggle { get; set; } = true;

    /// <summary>
    /// Whether changes are pushed to connected browsers in real time via SignalR.
    /// </summary>
    public bool EnableRealtimeUpdates { get; set; } = true;

    /// <summary>
    /// Optional authorization policy name required to access the UI. <c>null</c> means anonymous access.
    /// </summary>
    public string? AuthorizationPolicy { get; set; }

    /// <summary>
    /// Feature names that must never be shown or toggled through the UI.
    /// </summary>
    public ISet<string> HiddenFeatures { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Optional title shown in the UI header.
    /// </summary>
    public string Title { get; set; } = "Feature Flags";
}
