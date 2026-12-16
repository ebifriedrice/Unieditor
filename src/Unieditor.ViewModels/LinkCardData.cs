namespace Unieditor.ViewModels;

/// <summary>
/// Metadata used to create or update a link card block. <see cref="Url"/> is required;
/// every other field is optional and an empty or null optional field clears the matching
/// block attribute when updating an existing card.
/// </summary>
public sealed record LinkCardData(
    string Url,
    string? Title = null,
    string? Description = null,
    string? SiteName = null,
    string? ThumbnailUrl = null,
    string? Provider = null,
    string? FileName = null);
