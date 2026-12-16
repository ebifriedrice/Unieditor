namespace Unieditor.Avalonia.Services;

/// <summary>
/// Metadata extracted for a link card. <see cref="Url"/> is always a validated absolute
/// http or https URL; every other field is optional and is null when the source did not
/// provide a usable or safe value.
/// </summary>
public sealed record LinkMetadata(
    string Url,
    string? Title = null,
    string? Description = null,
    string? SiteName = null,
    string? ImageUrl = null,
    string? Provider = null,
    string? FileName = null);
