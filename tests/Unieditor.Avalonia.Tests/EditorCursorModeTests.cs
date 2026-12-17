using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

[CollectionDefinition(CursorModeCollection.Name, DisableParallelization = true)]
public sealed class CursorModeCollection
{
    public const string Name = "EditorCursorMode";
}

[Collection(CursorModeCollection.Name)]
public sealed class EditorCursorModeTests
{
    private static EditorViewModel ColumnsEditor()
    {
        var columns = new Node[]
        {
            BlockTestSupport.NonTextBlock(
                BlockTypes.Column,
                children: [BlockTestSupport.TextBlock(BlockTypes.Paragraph, "left")]),
            BlockTestSupport.NonTextBlock(
                BlockTypes.Column,
                children: [BlockTestSupport.TextBlock(BlockTypes.Paragraph, "right")]),
        };
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "alpha"),
            BlockTestSupport.TextBlock(
                BlockTypes.TodoList,
                "todo",
                BlockTestSupport.Attrs((AttributeKeys.Checked, false))),
            BlockTestSupport.NonTextBlock(BlockTypes.ColumnList, children: columns));
        return BlockTestSupport.EditorAt(document, new NodePath(0), 0);
    }

    private static void Pump(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private static void MoveMouse(Window window, UnieditorView view, Point pointInView)
    {
        window.MouseMove(BlockOverlayTestSupport.WindowPoint(view, window, pointInView), RawInputModifiers.None);
        Pump(window);
    }

    private static Point LinePointInView(UnieditorView view, RichTextLine line, double fractionsX = 0.25)
    {
        var local = new Point(
            Math.Max(4d, line.Bounds.Width * fractionsX),
            Math.Max(4d, line.Bounds.Height * 0.5));
        var inSurface = line.TranslatePoint(local, view.Surface);
        Assert.NotNull(inSurface);
        var inView = view.Surface.TranslatePoint(inSurface!.Value, view);
        Assert.NotNull(inView);
        return inView!.Value;
    }

    private static Point SplitterWindowPoint(ColumnListPanel panel, Window window, int splitterIndex = 0)
    {
        var left = panel.Children[splitterIndex];
        var right = panel.Children[splitterIndex + 1];
        var local = new Point(
            (left.Bounds.Right + right.Bounds.Left) / 2d,
            left.Bounds.Height / 2d);
        Assert.True(panel.TryHitSplitter(local, out var hit), $"Splitter hit test missed {local}.");
        Assert.Equal(splitterIndex, hit);
        var translated = panel.TranslatePoint(local, window);
        Assert.NotNull(translated);
        return translated!.Value;
    }

    [AvaloniaFact]
    public void CustomCursorOptInUsesDistinctCachedLucideBitmaps()
    {
        var previous = EditorCursors.UseCustomCursors;
        try
        {
            EditorCursors.UseCustomCursors = true;
            Assert.True(EditorCursors.UseCustomCursors);
            Assert.NotNull(EditorCursors.Arrow);
            Assert.NotNull(EditorCursors.IBeam);
            Assert.NotNull(EditorCursors.Hand);
            Assert.NotNull(EditorCursors.Pointer);
            Assert.NotNull(EditorCursors.Grab);
            Assert.NotNull(EditorCursors.Grabbing);
            Assert.NotNull(EditorCursors.ResizeHorizontal);
            Assert.True(EditorCursors.ArrowUsesCustomBitmap);
            Assert.True(EditorCursors.IBeamUsesCustomBitmap);
            Assert.True(EditorCursors.HandUsesCustomBitmap);
            Assert.True(EditorCursors.PointerUsesCustomBitmap);
            Assert.True(EditorCursors.GrabUsesCustomBitmap);
            Assert.True(EditorCursors.GrabbingUsesCustomBitmap);
            Assert.True(EditorCursors.ResizeHorizontalUsesCustomBitmap);
            Assert.Same(EditorCursors.Arrow, EditorCursors.Arrow);
            Assert.Same(EditorCursors.IBeam, EditorCursors.IBeam);
            Assert.Same(EditorCursors.Hand, EditorCursors.Hand);
            Assert.Same(EditorCursors.Hand, EditorCursors.Pointer);
            Assert.Same(EditorCursors.Grab, EditorCursors.Grab);
            Assert.Same(EditorCursors.Grabbing, EditorCursors.Grabbing);
            Assert.Same(EditorCursors.ResizeHorizontal, EditorCursors.ResizeHorizontal);

            var cursors = new[]
            {
                EditorCursors.Arrow,
                EditorCursors.IBeam,
                EditorCursors.Hand,
                EditorCursors.Grab,
                EditorCursors.Grabbing,
                EditorCursors.ResizeHorizontal,
            };
            for (int i = 0; i < cursors.Length; i++)
            {
                for (int j = i + 1; j < cursors.Length; j++)
                {
                    Assert.NotSame(cursors[i], cursors[j]);
                }
            }

            Assert.NotEqual(EditorCursors.ArrowHotspot, EditorCursors.PointerHotspot);
            Assert.NotEqual(EditorCursors.PointerHotspot, EditorCursors.GrabHotspot);
            Assert.NotEqual(EditorCursors.GrabHotspot, EditorCursors.GrabbingHotspot);
            Assert.NotEqual(EditorCursors.ArrowHotspot, EditorCursors.IBeamHotspot);
            Assert.Equal(EditorCursors.PointerHotspot, EditorCursors.HandHotspot);

            Assert.Same(EditorCursors.Hand, EditorCursorExtension.Resolve("Hand"));
            Assert.Same(EditorCursors.Hand, EditorCursorExtension.Resolve("Pointer"));
            Assert.Same(EditorCursors.IBeam, EditorCursorExtension.Resolve("IBeam"));
            Assert.Same(EditorCursors.Grab, EditorCursorExtension.Resolve("Grab"));
            Assert.Same(EditorCursors.Grabbing, EditorCursorExtension.Resolve("Grabbing"));
            Assert.Same(
                EditorCursors.ResizeHorizontal,
                EditorCursorExtension.Resolve("ResizeHorizontal"));
            Assert.Same(EditorCursors.Arrow, EditorCursorExtension.Resolve("Arrow"));
            Assert.Same(EditorCursors.Arrow, EditorCursorExtension.Resolve("unknown"));

            Assert.Equal("mouse-pointer-2", EditorCursorArt.LucideIconNameFor(EditorCursorKind.Arrow));
            Assert.Equal("text-cursor", EditorCursorArt.LucideIconNameFor(EditorCursorKind.IBeam));
            Assert.Equal("pointer", EditorCursorArt.LucideIconNameFor(EditorCursorKind.Pointer));
            Assert.Equal("hand-grab", EditorCursorArt.LucideIconNameFor(EditorCursorKind.Grab));
            Assert.Equal("hand-fist", EditorCursorArt.LucideIconNameFor(EditorCursorKind.Grabbing));
            Assert.Equal("move-horizontal", EditorCursorArt.LucideIconNameFor(EditorCursorKind.ResizeHorizontal));
        }
        finally
        {
            EditorCursors.UseCustomCursors = previous;
        }
    }

    [AvaloniaFact]
    public void DefaultModeStylesAndSplitterUsePlatformCursors()
    {
        var previous = EditorCursors.UseCustomCursors;
        try
        {
            EditorCursors.UseCustomCursors = false;
            var editor = ColumnsEditor();
            var view = new UnieditorView { Editor = editor };
            var window = TestThemeSupport.ShowView(view, 900, 600);
            try
            {
                Pump(window);
                InputTestSupport.FocusSurface(view.Surface);
                var titleBox = Assert.Single(
                    view.Surface.GetVisualDescendants().OfType<TextBox>(),
                    box => box.Classes.Contains("page-title"));
                Assert.Same(EditorCursors.IBeam, titleBox.Cursor);
                Assert.Equal("Ibeam", titleBox.Cursor?.ToString());

                var checkBox = Assert.Single(
                    view.Surface.GetVisualDescendants().OfType<CheckBox>(),
                    box => box.Classes.Contains("todo-checkbox"));
                Assert.Same(EditorCursors.Hand, checkBox.Cursor);
                Assert.Equal("Hand", checkBox.Cursor?.ToString());

                var paragraph = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
                BlockOverlayTestSupport.HoverBlock(window, view, paragraph);
                Assert.Same(EditorCursors.Hand, view.GutterPlusButton.Cursor);
                Assert.Same(EditorCursors.Hand, view.GutterDragHandle.Cursor);
                Assert.Equal("Hand", view.GutterDragHandle.Cursor?.ToString());

                var line = Assert.IsType<RichTextLine>(view.Surface.FindLine(paragraph));
                // Move over text and then over blank chrome to observe system Arrow and IBeam.
                MoveMouse(window, view, LinePointInView(view, line));
                Assert.Equal(EditorCursorKind.IBeam, view.SurfaceCursorKind);
                Assert.Same(EditorCursors.IBeam, view.Surface.Cursor);
                MoveMouse(window, view, new Point(view.Bounds.Width - 12d, view.Bounds.Height - 12d));
                Assert.Equal(EditorCursorKind.Arrow, view.SurfaceCursorKind);
                Assert.Same(EditorCursors.Arrow, view.Surface.Cursor);

                var panel = Assert.Single(view.Surface.GetVisualDescendants().OfType<ColumnListPanel>());
                var splitter = SplitterWindowPoint(panel, window);
                window.MouseMove(splitter, RawInputModifiers.None);
                Pump(window);
                Assert.Same(EditorCursors.ResizeHorizontal, panel.Cursor);
                Assert.Equal("SizeWestEast", panel.Cursor?.ToString());
                var left = panel.Children[0];
                var localInside = new Point(
                    left.Bounds.Left + Math.Min(20d, left.Bounds.Width / 2d),
                    left.Bounds.Height / 2d);
                var insideWindow = panel.TranslatePoint(localInside, window);
                Assert.NotNull(insideWindow);
                window.MouseMove(insideWindow!.Value, RawInputModifiers.None);
                Pump(window);
                Assert.Same(EditorCursors.Arrow, panel.Cursor);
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
    public void CustomModeStylesAndSplitterUseLucideCursors()
    {
        var previous = EditorCursors.UseCustomCursors;
        try
        {
            EditorCursors.UseCustomCursors = true;
            var editor = ColumnsEditor();
            var view = new UnieditorView { Editor = editor };
            var window = TestThemeSupport.ShowView(view, 900, 600);
            try
            {
                Pump(window);
                InputTestSupport.FocusSurface(view.Surface);
                var titleBox = Assert.Single(
                    view.Surface.GetVisualDescendants().OfType<TextBox>(),
                    box => box.Classes.Contains("page-title"));
                Assert.Same(EditorCursors.IBeam, titleBox.Cursor);

                var checkBox = Assert.Single(
                    view.Surface.GetVisualDescendants().OfType<CheckBox>(),
                    box => box.Classes.Contains("todo-checkbox"));
                Assert.Same(EditorCursors.Hand, checkBox.Cursor);

                var paragraph = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
                BlockOverlayTestSupport.HoverBlock(window, view, paragraph);
                Assert.Same(EditorCursors.Hand, view.GutterPlusButton.Cursor);
                Assert.Same(EditorCursors.Grab, view.GutterDragHandle.Cursor);

                var line = Assert.IsType<RichTextLine>(view.Surface.FindLine(paragraph));
                MoveMouse(window, view, LinePointInView(view, line));
                Assert.Equal(EditorCursorKind.IBeam, view.SurfaceCursorKind);
                Assert.Same(EditorCursors.IBeam, view.Surface.Cursor);
                MoveMouse(window, view, new Point(view.Bounds.Width - 12d, view.Bounds.Height - 12d));
                Assert.Equal(EditorCursorKind.Arrow, view.SurfaceCursorKind);
                Assert.Same(EditorCursors.Arrow, view.Surface.Cursor);

                var panel = Assert.Single(view.Surface.GetVisualDescendants().OfType<ColumnListPanel>());
                var splitter = SplitterWindowPoint(panel, window);
                window.MouseMove(splitter, RawInputModifiers.None);
                Pump(window);
                Assert.Same(EditorCursors.ResizeHorizontal, panel.Cursor);
                var left = panel.Children[0];
                var localInside = new Point(
                    left.Bounds.Left + Math.Min(20d, left.Bounds.Width / 2d),
                    left.Bounds.Height / 2d);
                var insideWindow = panel.TranslatePoint(localInside, window);
                Assert.NotNull(insideWindow);
                window.MouseMove(insideWindow!.Value, RawInputModifiers.None);
                Pump(window);
                Assert.Same(EditorCursors.Arrow, panel.Cursor);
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
    public void CustomModeDragShowsLucideGrabGrabbingAndRestoresArrow()
    {
        var previous = EditorCursors.UseCustomCursors;
        try
        {
            EditorCursors.UseCustomCursors = true;
            var (window, view, editor) = BlockOverlayTestSupport.ShowView(["alpha", "bravo", "charlie"]);
            try
            {
                var source = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
                var target = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
                var targetRect = BlockOverlayTestSupport.BlockRectInView(view, target);
                var dropPoint = new Point(targetRect.Left + 100d, targetRect.Top + 8d);
                var sourceRow = Assert.IsType<BlockRow>(view.Surface.FindBlockRow(source));
                BlockOverlayTestSupport.HoverBlock(window, view, source);
                Assert.Same(EditorCursors.Grab, sourceRow.DragHandle.Cursor);

                var handleCenter = BlockOverlayTestSupport.ControlRectInView(view, sourceRow.DragHandle).Center;
                var handleWindow = BlockOverlayTestSupport.WindowPoint(view, window, handleCenter);
                window.MouseDown(handleWindow, MouseButton.Left, RawInputModifiers.None);
                window.MouseMove(
                    BlockOverlayTestSupport.WindowPoint(view, window, dropPoint),
                    RawInputModifiers.LeftMouseButton);
                Pump(window);
                Assert.True(view.IsBlockDragActive);
                Assert.Same(EditorCursors.Grabbing, view.Surface.Cursor);
                Assert.Same(EditorCursors.Grabbing, sourceRow.DragHandle.Cursor);
                Assert.Same(EditorCursors.Grabbing, view.Cursor);

                window.MouseUp(
                    BlockOverlayTestSupport.WindowPoint(view, window, dropPoint),
                    MouseButton.Left,
                    RawInputModifiers.None);
                Pump(window);
                Assert.False(view.IsBlockDragActive);
                Assert.Same(EditorCursors.Grab, sourceRow.DragHandle.Cursor);
                Assert.Same(EditorCursors.Arrow, view.Cursor);
                Assert.NotSame(EditorCursors.Grabbing, view.Surface.Cursor);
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
}
