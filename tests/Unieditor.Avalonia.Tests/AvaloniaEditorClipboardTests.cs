using Unieditor.Avalonia.Input;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class AvaloniaEditorClipboardTests
{
    [Fact]
    public async Task RichPayloadRoundTripsWhenSystemTextMatches()
    {
        string? systemText = null;
        var clipboard = new AvaloniaEditorClipboard(
            () => Task.FromResult<string?>(systemText),
            text =>
            {
                systemText = text;
                return Task.CompletedTask;
            });
        var payload = new ClipboardPayload("hello", new Document(new Node(BlockTypes.Page)));

        await clipboard.SetAsync(payload, TestContext.Current.CancellationToken);

        Assert.Equal("hello", systemText);
        var restored = await clipboard.GetAsync(TestContext.Current.CancellationToken);
        Assert.Same(payload, restored);
    }

    [Fact]
    public async Task ExternalPlainTextReturnsPlainPayload()
    {
        string? systemText = "external";
        var clipboard = new AvaloniaEditorClipboard(
            () => Task.FromResult<string?>(systemText),
            text =>
            {
                systemText = text;
                return Task.CompletedTask;
            });
        await clipboard.SetAsync(new ClipboardPayload("mine", new Document(new Node(BlockTypes.Page))), TestContext.Current.CancellationToken);
        systemText = "changed outside";

        var restored = await clipboard.GetAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(restored);
        Assert.Equal("changed outside", restored!.PlainText);
        Assert.Null(restored.RichDocument);
        Assert.False(restored.HasRichContent);
    }

    [Fact]
    public async Task EmptyOrMissingClipboardReturnsNullWithoutThrowing()
    {
        string? systemText = string.Empty;
        var clipboard = new AvaloniaEditorClipboard(
            () => Task.FromResult<string?>(systemText),
            _ => Task.CompletedTask);

        Assert.Null(await clipboard.GetAsync(TestContext.Current.CancellationToken));

        systemText = null;
        Assert.Null(await clipboard.GetAsync(TestContext.Current.CancellationToken));

        var missing = new AvaloniaEditorClipboard(() => null);
        await missing.SetAsync(new ClipboardPayload("text", null), TestContext.Current.CancellationToken);
        Assert.Null(await missing.GetAsync(TestContext.Current.CancellationToken));

        var throwing = new AvaloniaEditorClipboard(() => throw new InvalidOperationException("no clipboard"));
        await throwing.SetAsync(new ClipboardPayload("text", null), TestContext.Current.CancellationToken);
        Assert.Null(await throwing.GetAsync(TestContext.Current.CancellationToken));

        var throwingOps = new AvaloniaEditorClipboard(
            () => Task.FromException<string?>(new InvalidOperationException("read failed")),
            _ => Task.FromException(new InvalidOperationException("write failed")));
        await throwingOps.SetAsync(new ClipboardPayload("text", null), TestContext.Current.CancellationToken);
        Assert.Null(await throwingOps.GetAsync(TestContext.Current.CancellationToken));
    }
}
