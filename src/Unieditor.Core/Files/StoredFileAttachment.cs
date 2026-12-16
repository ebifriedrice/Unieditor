namespace Unieditor.Core.Files;

/// <summary>
/// Metadata for a file attached to an image or file block. <see cref="Url"/> is the stable
/// locator stored in document JSON (local attachments use a <c>file://</c> URI under the
/// application attachment folder, remote attachments may use http or https), while the
/// remaining fields describe the file for display and preview selection. The record contains
/// no bytes: document snapshots stay small and serializable.
/// </summary>
public sealed record StoredFileAttachment(
    string Url,
    string FileName,
    long FileSize,
    string MimeType,
    FileMediaKind MediaKind);
