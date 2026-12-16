using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Services;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Unieditor.ViewModels.Presentation;
using Xunit;

namespace Unieditor.Avalonia.Tests;

[Collection(CursorModeCollection.Name)]
public sealed class InlineLinkInteractionTests
{
    private sealed class MutableClock
    {
        public DateTime Now { get; private set; } = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        public DateTime Read() => Now;

        public void Advance() => Now = Now.AddSeconds(2);
    }

    private static (Window Window, EditorSurface Surface, EditorViewModel Editor, MutableClock Clock) Show(
        EditorViewModel editor,
        double width = 800,
        double height = 600,
        ILongPressScheduler? longPressScheduler = null)
    {
        var clock = new MutableClock();
        var (window, surface) = InputTestSupport.ShowEditor(
            editor,
            clock.Read,
            width: width,
            height: height,
            longPressScheduler: longPressScheduler);
        window.UpdateLayout();
        return (window, surface, editor, clock);
    }

    private static EditorViewModel LinkEditor(
        string before = "before ",
        string linkText = "link text",
        string? href = "https://example.com/docs",
        string after = " after",
        string? math = null)
    {
        var inserts = new List<TextInsert>();
        if (before.Length > 0)
        {
            inserts.Add(new TextInsert(before));
        }

        inserts.Add(new TextInsert(
            linkText,
            href is null ? null : BlockTestSupport.Attrs((InlineKeys.Href, href))));
        if (math is not null)
        {
            inserts.Add(new TextInsert("\uFFFC", BlockTestSupport.Attrs((InlineRun.InlineMathKey, math))));
        }

        if (after.Length > 0)
        {
            inserts.Add(new TextInsert(after));
        }

        var document = BlockTestSupport.Page(
            BlockTestSupport.RichTextBlock(BlockTypes.Paragraph, new TextDelta(inserts.ToArray())));
        return BlockTestSupport.EditorAt(document, new NodePath(0), 0);
    }

    private static RichTextLine LineOf(EditorSurface surface, EditorViewModel editor)
    {
        var block = Assert.IsAssignableFrom<TextBlockViewModel>(editor.Blocks[0]);
        return Assert.IsType<RichTextLine>(surface.FindLine(block));
    }

    private static Point SurfacePointForOffset(
        EditorSurface surface,
        RichTextLine line,
        int offset,
        int rectIndex = 0)
    {
        var rects = line.GetSelectionRects(offset, 1);
        Assert.NotEmpty(rects);
        var index = Math.Clamp(rectIndex, 0, rects.Count - 1);
        var rect = rects[index];
        var local = new Point(
            rect.X + Math.Max(rect.Width * 0.25d, 0.25d),
            rect.Y + rect.Height * 0.5);
        var translated = line.TranslatePoint(local, surface);
        Assert.NotNull(translated);
        return translated!.Value;
    }

    private static Point ToWindow(Window window, EditorSurface surface, Point surfacePoint)
    {
        var translated = surface.TranslatePoint(surfacePoint, window);
        Assert.NotNull(translated);
        return translated!.Value;
    }

    private static void MoveMouse(Window window, EditorSurface surface, Point surfacePoint)
    {
        window.MouseMove(ToWindow(window, surface, surfacePoint), RawInputModifiers.None);
        window.UpdateLayout();
    }

    private static void ClickSurfacePoint(Window window, EditorSurface surface, Point surfacePoint)
    {
        InputTestSupport.Click(window, ToWindow(window, surface, surfacePoint));
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private static void TouchTap(Window window, Point windowPoint)
    {
        using var touch = window.TouchBegin(windowPoint, RawInputModifiers.None);
        window.TouchEnd(touch, windowPoint, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private static List<Uri> CaptureLaunches(EditorSurface surface)
    {
        var launched = new List<Uri>();
        surface.LaunchUriAsyncOverride = uri =>
        {
            launched.Add(uri);
            return Task.FromResult(true);
        };
        return launched;
    }

    [AvaloniaFact]
    public void HoveringLinkShowsPointerCursorAndNonLinkTextKeepsIBeam()
    {
        var editor = LinkEditor();
        var (window, surface, _, clock) = Show(editor);
        try
        {
            surface.UpdateLayout();
            var line = LineOf(surface, editor);
            MoveMouse(window, surface, SurfacePointForOffset(surface, line, 8));
            Assert.Equal(EditorCursorKind.Pointer, surface.CurrentCursorKind);
            Assert.Same(EditorCursors.Hand, surface.Cursor);
            Assert.False(surface.IsTextCursorActive);

            MoveMouse(window, surface, SurfacePointForOffset(surface, line, 1));
            Assert.Equal(EditorCursorKind.IBeam, surface.CurrentCursorKind);
            Assert.Same(EditorCursors.IBeam, surface.Cursor);

            MoveMouse(window, surface, new Point(surface.Bounds.Width - 12d, surface.Bounds.Height - 12d));
            Assert.Equal(EditorCursorKind.Arrow, surface.CurrentCursorKind);
            Assert.Same(EditorCursors.Arrow, surface.Cursor);

            editor.IsEditable = false;
            window.UpdateLayout();
            clock.Advance();
            MoveMouse(window, surface, SurfacePointForOffset(surface, line, 8));
            Assert.Equal(EditorCursorKind.Pointer, surface.CurrentCursorKind);
            Assert.Same(EditorCursors.Hand, surface.Cursor);

            MoveMouse(window, surface, SurfacePointForOffset(surface, line, 1));
            Assert.Equal(EditorCursorKind.Arrow, surface.CurrentCursorKind);
            Assert.Same(EditorCursors.Arrow, surface.Cursor);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void HoverCursorRefreshesWhenDocumentAndScrollChangeUnderPointer()
    {
        var editor = LinkEditor();
        var (window, surface, _, _) = Show(editor, height: 300);
        try
        {
            surface.UpdateLayout();
            var line = LineOf(surface, editor);
            var point = SurfacePointForOffset(surface, line, 8);
            MoveMouse(window, surface, point);
            Assert.Equal(EditorCursorKind.Pointer, surface.CurrentCursorKind);

            var plainDocument = BlockTestSupport.Page(
                BlockTestSupport.RichTextBlock(
                    BlockTypes.Paragraph,
                    new TextDelta(new TextInsert("before link text after"))));
            editor.ReplaceDocument(plainDocument, clearHistory: false);
            window.UpdateLayout();
            MoveMouse(window, surface, point);
            Assert.Equal(EditorCursorKind.IBeam, surface.CurrentCursorKind);

            var nodes = new List<Node>
            {
                BlockTestSupport.RichTextBlock(
                    BlockTypes.Paragraph,
                    new TextDelta(
                        new TextInsert("before "),
                        new TextInsert(
                            "link",
                            BlockTestSupport.Attrs((InlineKeys.Href, "https://example.com/scroll"))))),
            };
            for (int i = 0; i < 40; i++)
            {
                nodes.Add(BlockTestSupport.TextBlock(BlockTypes.Paragraph, $"filler line {i}"));
            }

            editor.ReplaceDocument(BlockTestSupport.Page(nodes.ToArray()), clearHistory: false);
            window.UpdateLayout();
            var scrolledLine = LineOf(surface, editor);
            var linkPoint = SurfacePointForOffset(surface, scrolledLine, 7);
            MoveMouse(window, surface, linkPoint);
            Assert.Equal(EditorCursorKind.Pointer, surface.CurrentCursorKind);

            surface.ScrollViewer!.Offset = new Vector(0, 320d);
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.NotEqual(EditorCursorKind.Pointer, surface.CurrentCursorKind);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CustomCursorOptInLinkHoverUsesLucidePointerCursor()
    {
        var previous = EditorCursors.UseCustomCursors;
        try
        {
            EditorCursors.UseCustomCursors = true;
            var editor = LinkEditor();
            var (window, surface, _, _) = Show(editor);
            try
            {
                surface.UpdateLayout();
                var line = LineOf(surface, editor);
                MoveMouse(window, surface, SurfacePointForOffset(surface, line, 9));
                Assert.Equal(EditorCursorKind.Pointer, surface.CurrentCursorKind);
                Assert.Same(EditorCursors.Hand, surface.Cursor);
                Assert.True(EditorCursors.HandUsesCustomBitmap);
                Assert.True(EditorCursors.PointerUsesCustomBitmap);

                MoveMouse(window, surface, SurfacePointForOffset(surface, line, 1));
                Assert.Equal(EditorCursorKind.IBeam, surface.CurrentCursorKind);
                Assert.Same(EditorCursors.IBeam, surface.Cursor);
                Assert.True(EditorCursors.IBeamUsesCustomBitmap);
            }
            finally
            {
                window.Close();
                editor.Dispose();
            }
        }
        finally
        {
            EditorCursors.UseCustomCursors = previous;
        }
    }

    [AvaloniaFact]
    public void MouseClickOnInlineLinkLaunchesUriAndRegularTextDoesNot()
    {
        var editor = LinkEditor();
        var launched = new List<Uri>();
        var (window, surface, _, clock) = Show(editor);
        try
        {
            surface.UpdateLayout();
            launched = CaptureLaunches(surface);
            var line = LineOf(surface, editor);
            var documentBefore = editor.State.Document;

            ClickSurfacePoint(window, surface, SurfacePointForOffset(surface, line, 1));
            Assert.Empty(launched);

            clock.Advance();
            ClickSurfacePoint(window, surface, SurfacePointForOffset(surface, line, 9));
            var uri = Assert.Single(launched);
            Assert.Equal("https://example.com/docs", uri.AbsoluteUri);
            Assert.Same(documentBefore, editor.State.Document);
            Assert.Equal(0, editor.State.History.UndoCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void MouseDragOverLinkSelectsRangeWithoutLaunching()
    {
        var editor = LinkEditor();
        var launched = new List<Uri>();
        var (window, surface, _, _) = Show(editor);
        try
        {
            surface.UpdateLayout();
            launched = CaptureLaunches(surface);
            var line = LineOf(surface, editor);
            var start = ToWindow(window, surface, SurfacePointForOffset(surface, line, 8));
            var end = ToWindow(window, surface, SurfacePointForOffset(surface, line, 14));

            window.MouseDown(start, MouseButton.Left, RawInputModifiers.None);
            window.MouseMove(end, RawInputModifiers.LeftMouseButton);
            window.MouseUp(end, MouseButton.Left, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.Empty(launched);
            Assert.NotNull(editor.Selection);
            Assert.False(editor.Selection!.IsCollapsed);
            Assert.Equal(8, editor.Selection.Start.Offset);
            Assert.Equal(14, editor.Selection.End.Offset);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void MouseDoubleAndTripleClickSelectWordThenBlockWithoutExtraLaunch()
    {
        var editor = LinkEditor(before: "x ", linkText: "link text", after: " y");
        var launched = new List<Uri>();
        var (window, surface, _, _) = Show(editor);
        try
        {
            surface.UpdateLayout();
            launched = CaptureLaunches(surface);
            var line = LineOf(surface, editor);
            var point = SurfacePointForOffset(surface, line, 3);

            ClickSurfacePoint(window, surface, point);
            Assert.Single(launched);
            Assert.True(editor.Selection!.IsCollapsed);

            ClickSurfacePoint(window, surface, point);
            Assert.Single(launched);
            Assert.Equal(new DocumentSelection(new NodePath(0), 2, 6), editor.Selection);

            ClickSurfacePoint(window, surface, point);
            Assert.Single(launched);
            Assert.Equal(new DocumentSelection(new NodePath(0), 0, 13), editor.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TouchTapOpensLinkWhileLongPressScrollAndMultiTapKeepSelectionSemantics()
    {
        var scheduler = new FakeLongPressScheduler();
        var editor = LinkEditor();
        var launched = new List<Uri>();
        var (window, surface, _, clock) = Show(editor, longPressScheduler: scheduler);
        try
        {
            surface.UpdateLayout();
            launched = CaptureLaunches(surface);
            var line = LineOf(surface, editor);
            var linkPoint = ToWindow(window, surface, SurfacePointForOffset(surface, line, 9));

            TouchTap(window, linkPoint);
            Assert.Equal("https://example.com/docs", Assert.Single(launched).AbsoluteUri);

            launched.Clear();
            clock.Advance();
            using (var touch = window.TouchBegin(linkPoint, RawInputModifiers.None))
            {
                scheduler.Fire();
                window.TouchEnd(touch, linkPoint, RawInputModifiers.None);
            }

            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.Empty(launched);
            Assert.NotNull(editor.Selection);
            Assert.False(editor.Selection!.IsCollapsed);

            launched.Clear();
            editor.SetCaret(new DocumentPosition(new NodePath(0), 0));
            clock.Advance();
            using (var touch = window.TouchBegin(linkPoint, RawInputModifiers.None))
            {
                window.TouchMove(touch, linkPoint + new Vector(0, 30), RawInputModifiers.None);
                window.TouchEnd(touch, linkPoint + new Vector(0, 30), RawInputModifiers.None);
            }

            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.Empty(launched);

            launched.Clear();
            clock.Advance();
            TouchTap(window, linkPoint);
            Assert.Single(launched);
            TouchTap(window, linkPoint);
            Assert.Single(launched);
            Assert.Equal(new DocumentSelection(new NodePath(0), 7, 11), editor.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ReadOnlyEditorOpensLinksOnMouseClickAndTouchTap()
    {
        var editor = LinkEditor();
        editor.IsEditable = false;
        var launched = new List<Uri>();
        var (window, surface, _, clock) = Show(editor);
        try
        {
            surface.UpdateLayout();
            launched = CaptureLaunches(surface);
            var line = LineOf(surface, editor);
            var surfacePoint = SurfacePointForOffset(surface, line, 8);

            ClickSurfacePoint(window, surface, surfacePoint);
            Assert.Equal("https://example.com/docs", Assert.Single(launched).AbsoluteUri);

            launched.Clear();
            clock.Advance();
            TouchTap(window, ToWindow(window, surface, surfacePoint));
            Assert.Equal("https://example.com/docs", Assert.Single(launched).AbsoluteUri);

            launched.Clear();
            clock.Advance();
            var start = ToWindow(window, surface, SurfacePointForOffset(surface, line, 8));
            var end = ToWindow(window, surface, SurfacePointForOffset(surface, line, 14));
            window.MouseDown(start, MouseButton.Left, RawInputModifiers.None);
            window.MouseMove(end, RawInputModifiers.LeftMouseButton);
            window.MouseUp(end, MouseButton.Left, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            Assert.Empty(launched);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void LinkHitTestingHandlesBoundariesAdjacentFormattingAndInlineMath()
    {
        var editor = LinkEditor(
            before: "pre ",
            linkText: "link",
            href: "https://example.com/link",
            after: " post",
            math: "x^2");
        var launched = new List<Uri>();
        var (window, surface, _, clock) = Show(editor);
        try
        {
            surface.UpdateLayout();
            launched = CaptureLaunches(surface);
            var line = LineOf(surface, editor);

            var linkPoint = SurfacePointForOffset(surface, line, 5);
            Assert.True(surface.TryGetLinkAt(linkPoint, out var href));
            Assert.Equal("https://example.com/link", href);

            var beforePoint = SurfacePointForOffset(surface, line, 2);
            Assert.False(surface.TryGetLinkAt(beforePoint, out _));
            var afterPoint = SurfacePointForOffset(surface, line, 9);
            Assert.False(surface.TryGetLinkAt(afterPoint, out _));
            var mathPoint = SurfacePointForOffset(surface, line, 8);
            Assert.False(surface.TryGetLinkAt(mathPoint, out _));

            var linkBounds = line.GetRangeBounds(4, 4);
            var leftOfLink = line.TranslatePoint(
                new Point(linkBounds.Left - 2d, linkBounds.Top + linkBounds.Height * 0.5d),
                surface);
            Assert.NotNull(leftOfLink);
            Assert.False(surface.TryGetLinkAt(leftOfLink!.Value, out _));
            var rightOfLink = line.TranslatePoint(
                new Point(linkBounds.Right + 2d, linkBounds.Top + linkBounds.Height * 0.5d),
                surface);
            Assert.NotNull(rightOfLink);
            Assert.False(surface.TryGetLinkAt(rightOfLink!.Value, out _));

            ClickSurfacePoint(window, surface, beforePoint);
            clock.Advance();
            ClickSurfacePoint(window, surface, mathPoint);
            clock.Advance();
            ClickSurfacePoint(window, surface, leftOfLink!.Value);
            clock.Advance();
            ClickSurfacePoint(window, surface, rightOfLink!.Value);
            Assert.Empty(launched);

            clock.Advance();
            ClickSurfacePoint(window, surface, linkPoint);
            Assert.Equal("https://example.com/link", Assert.Single(launched).AbsoluteUri);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void WrappedLinkLinesHitTestAndOpenAcrossVisualLines()
    {
        const string linkText = "a long link label that wraps across several visual lines nicely";
        var editor = LinkEditor(
            before: "Start ",
            linkText: linkText,
            href: "https://example.com/wrapped",
            after: " end");
        var launched = new List<Uri>();
        var (window, surface, _, clock) = Show(editor, width: 300, height: 600);
        try
        {
            surface.UpdateLayout();
            launched = CaptureLaunches(surface);
            var line = LineOf(surface, editor);
            Assert.True(line.LineCount > 1);

            const int linkStart = 6;
            int linkLength = linkText.Length;
            var pointsByLine = new SortedDictionary<int, Point>();
            for (int offset = linkStart; offset < linkStart + linkLength; offset++)
            {
                var rects = line.GetSelectionRects(offset, 1);
                if (rects.Count == 0)
                {
                    continue;
                }

                var rect = rects[0];
                var key = (int)Math.Round(rect.Y);
                if (!pointsByLine.ContainsKey(key))
                {
                    pointsByLine[key] = SurfacePointForOffset(surface, line, offset);
                }
            }

            Assert.True(pointsByLine.Count >= 2, $"Expected wrapped link lines, got {pointsByLine.Count}.");
            foreach (var point in pointsByLine.Values)
            {
                Assert.True(surface.TryGetLinkAt(point, out var href));
                Assert.Equal("https://example.com/wrapped", href);
            }

            int launchesBefore = launched.Count;
            foreach (var point in pointsByLine.Values)
            {
                clock.Advance();
                ClickSurfacePoint(window, surface, point);
            }

            Assert.Equal(launchesBefore + pointsByLine.Count, launched.Count);
            Assert.All(launched, uri => Assert.Equal("https://example.com/wrapped", uri.AbsoluteUri));

            clock.Advance();
            ClickSurfacePoint(window, surface, SurfacePointForOffset(surface, line, 0));
            Assert.Equal(launchesBefore + pointsByLine.Count, launched.Count);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void SurrogatePairAndSpaceLinkCharactersHitAndOpen()
    {
        var editor = LinkEditor(
            before: "a ",
            linkText: "\U0001F600 x",
            href: "https://example.com/emoji",
            after: " b");
        var launched = new List<Uri>();
        var (window, surface, _, clock) = Show(editor);
        try
        {
            surface.UpdateLayout();
            launched = CaptureLaunches(surface);
            var line = LineOf(surface, editor);

            var emojiBounds = line.GetRangeBounds(2, 2);
            var emojiLocal = new Point(
                emojiBounds.X + emojiBounds.Width * 0.5d,
                emojiBounds.Y + emojiBounds.Height * 0.5d);
            var emojiPoint = line.TranslatePoint(emojiLocal, surface);
            Assert.NotNull(emojiPoint);
            Assert.True(surface.TryGetLinkAt(emojiPoint!.Value, out var emojiHref));
            Assert.Equal("https://example.com/emoji", emojiHref);
            ClickSurfacePoint(window, surface, emojiPoint.Value);
            Assert.Equal("https://example.com/emoji", Assert.Single(launched).AbsoluteUri);

            var spaceRects = line.GetSelectionRects(4, 1);
            Assert.NotEmpty(spaceRects);
            clock.Advance();
            var spaceLocal = new Point(
                spaceRects[0].X + spaceRects[0].Width * 0.5d,
                spaceRects[0].Y + spaceRects[0].Height * 0.5d);
            var spacePoint = line.TranslatePoint(spaceLocal, surface);
            Assert.NotNull(spacePoint);
            Assert.True(surface.TryGetLinkAt(spacePoint!.Value, out _));
            ClickSurfacePoint(window, surface, spacePoint.Value);
            Assert.Equal(2, launched.Count);

            clock.Advance();
            ClickSurfacePoint(window, surface, SurfacePointForOffset(surface, line, 7));
            Assert.Equal(2, launched.Count);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void AllTextBearingBlockTypesSupportInlineLinkClicks()
    {
        var blockTypes = new[]
        {
            BlockTypes.Paragraph,
            BlockTypes.Heading,
            BlockTypes.BulletedList,
            BlockTypes.NumberedList,
            BlockTypes.TodoList,
            BlockTypes.Quote,
            BlockTypes.Code,
            BlockTypes.Callout,
        };
        var nodes = new Node[blockTypes.Length];
        for (int i = 0; i < blockTypes.Length; i++)
        {
            var href = $"https://example.com/block-{i}";
            var delta = new TextDelta(
                new TextInsert("open "),
                new TextInsert("link", BlockTestSupport.Attrs((InlineKeys.Href, href))));
            var attrs = blockTypes[i] == BlockTypes.TodoList
                ? BlockTestSupport.Attrs((AttributeKeys.Checked, false))
                : blockTypes[i] == BlockTypes.Heading
                    ? BlockTestSupport.Attrs((AttributeKeys.Level, 2))
                    : null;
            nodes[i] = BlockTestSupport.RichTextBlock(blockTypes[i], delta, attrs);
        }

        var editor = BlockTestSupport.EditorAt(BlockTestSupport.Page(nodes), new NodePath(0), 0);
        var launched = new List<Uri>();
        var (window, surface, _, clock) = Show(editor, width: 800, height: 1200);
        try
        {
            surface.UpdateLayout();
            launched = CaptureLaunches(surface);
            for (int i = 0; i < blockTypes.Length; i++)
            {
                var block = Assert.IsAssignableFrom<TextBlockViewModel>(editor.Blocks[i]);
                var line = Assert.IsType<RichTextLine>(surface.FindLine(block));
                var point = SurfacePointForOffset(surface, line, 6);
                Assert.True(surface.TryGetLinkAt(point, out var href));
                Assert.Equal($"https://example.com/block-{i}", href);
                clock.Advance();
                ClickSurfacePoint(window, surface, point);
            }

            Assert.Equal(blockTypes.Length, launched.Count);
            for (int i = 0; i < blockTypes.Length; i++)
            {
                Assert.Equal($"https://example.com/block-{i}", launched[i].AbsoluteUri);
            }
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void InvalidAndUnsafeInlineTargetsAreIgnoredWhileMailtoWorks()
    {
        string[] valid =
        [
            "https://example.com",
            "http://example.com/path?x=1",
            "mailto:docs@example.com",
        ];
        foreach (var url in valid)
        {
            Assert.True(LinkUriHelper.TryCreateLaunchUri(url, allowMailto: true, out var uri));
            Assert.NotNull(uri);
        }

        string?[] invalid =
        [
            null,
            "",
            "   ",
            "relative/path",
            "/absolute/path",
            "javascript:alert(1)",
            "file:///tmp/file",
            "data:text/plain,hi",
            "mailto:",
            "mailto:  ",
            "http://",
            "http://[",
            "https://exa mple.com",
        ];
        foreach (var url in invalid)
        {
            Assert.False(LinkUriHelper.TryCreateLaunchUri(url, allowMailto: true, out _));
        }

        Assert.False(LinkUriHelper.TryCreateLaunchUri("mailto:docs@example.com", allowMailto: false, out _));
        Assert.False(LinkCardBlockView.TryCreateLaunchUri("mailto:docs@example.com", out _));
        Assert.True(LinkCardBlockView.TryCreateLaunchUri("https://example.com", out _));

        var editor = LinkEditor(href: "javascript:alert(1)");
        var launched = new List<Uri>();
        var (window, surface, _, _) = Show(editor);
        try
        {
            surface.UpdateLayout();
            launched = CaptureLaunches(surface);
            var line = LineOf(surface, editor);
            var point = SurfacePointForOffset(surface, line, 8);
            Assert.True(surface.TryGetLinkAt(point, out var href));
            Assert.Equal("javascript:alert(1)", href);
            ClickSurfacePoint(window, surface, point);
            Assert.Empty(launched);
            Assert.False(surface.TryGetLaunchUriAt(point, out _));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }

        var mailEditor = LinkEditor(href: "mailto:docs@example.com");
        var (mailWindow, mailSurface, _, _) = Show(mailEditor);
        try
        {
            mailSurface.UpdateLayout();
            var launchedMail = CaptureLaunches(mailSurface);
            var line = LineOf(mailSurface, mailEditor);
            ClickSurfacePoint(mailWindow, mailSurface, SurfacePointForOffset(mailSurface, line, 8));
            Assert.Equal("mailto:docs@example.com", Assert.Single(launchedMail).AbsoluteUri);
            Assert.Equal("mailto", launchedMail[0].Scheme);
        }
        finally
        {
            mailWindow.Close();
            mailEditor.Dispose();
        }
    }

    [AvaloniaFact]
    public void LaunchFailuresAndThrowingOverridesNeverThrow()
    {
        var editor = LinkEditor();
        var (window, surface, _, _) = Show(editor);
        try
        {
            surface.UpdateLayout();
            var line = LineOf(surface, editor);
            var point = SurfacePointForOffset(surface, line, 8);
            surface.LaunchUriAsyncOverride = _ => Task.FromException<bool>(
                new InvalidOperationException("launcher failure"));
            var opened = surface.TryOpenLinkAtAsync(point).GetAwaiter().GetResult();
            Assert.False(opened);

            surface.LaunchUriAsyncOverride = _ => throw new InvalidOperationException("sync failure");
            ClickSurfacePoint(window, surface, point);
            Assert.True(true);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
