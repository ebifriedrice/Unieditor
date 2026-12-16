using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Input;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class EditorSurfaceImeTests
{
    private static EditorViewModel TextEditor(string text, int offset = 0)
    {
        return BlockTestSupport.EditorAt(
            BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, text)),
            new NodePath(0),
            offset);
    }

    private static EditorImeClient FocusAndGetClient(EditorSurface surface)
    {
        InputTestSupport.FocusSurface(surface);
        return Assert.IsType<EditorImeClient>(surface.ImeClient);
    }

    private static TextInputMethodClient? RaiseClientRequest(EditorSurface surface)
    {
        var args = new TextInputMethodClientRequestedEventArgs
        {
            RoutedEvent = InputElement.TextInputMethodClientRequestedEvent,
        };
        surface.RaiseEvent(args);
        return args.Client;
    }

    [AvaloniaFact]
    public void ClientRequestSuppliesImeClientAndAdvertisesCapabilities()
    {
        var editor = TextEditor("abc", 1);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);
            var existing = Assert.IsType<EditorImeClient>(surface.ImeClient);
            TextInputMethodClientRequestedEventArgs? requested = null;
            surface.AddHandler(
                InputElement.TextInputMethodClientRequestedEvent,
                (_, e) => requested = e,
                RoutingStrategies.Bubble);

            var query = new TextInputMethodClientRequestedEventArgs
            {
                RoutedEvent = InputElement.TextInputMethodClientRequestedEvent,
            };
            surface.RaiseEvent(query);

            Assert.NotNull(requested);
            Assert.Same(query, requested);
            var client = Assert.IsType<EditorImeClient>(query.Client);
            Assert.Same(existing, client);
            Assert.Same(client, surface.ImeClient);
            Assert.Same(surface, client.TextViewVisual);
            Assert.True(client.SupportsPreedit);
            Assert.True(client.SupportsSurroundingText);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ClientRequestReturnsNoClientWhenEditorIsMissingOrReadOnly()
    {
        var surface = new EditorSurface();
        var window = TestThemeSupport.ShowSurface(surface);
        EditorViewModel? readOnlyEditor = null;
        try
        {
            InputTestSupport.FocusSurface(surface);
            Assert.Null(RaiseClientRequest(surface));

            readOnlyEditor = TextEditor("abc", 1);
            readOnlyEditor.IsEditable = false;
            surface.Editor = readOnlyEditor;

            Assert.Null(RaiseClientRequest(surface));
        }
        finally
        {
            window.Close();
            readOnlyEditor?.Dispose();
        }
    }

    [AvaloniaFact]
    public void SettingEditorWhileFocusedRequerysImeClientAndSuppliesClient()
    {
        var surface = new EditorSurface();
        var window = TestThemeSupport.ShowSurface(surface);
        EditorViewModel? editor = null;
        try
        {
            int requeryRequests = 0;
            var requested = new List<TextInputMethodClient>();
            surface.AddHandler(
                InputMethod.TextInputMethodClientRequeryRequestedEvent,
                (_, _) =>
                {
                    requeryRequests++;
                    var client = RaiseClientRequest(surface);
                    if (client is not null)
                    {
                        requested.Add(client);
                    }
                },
                RoutingStrategies.Bubble);

            InputTestSupport.FocusSurface(surface);
            Assert.Equal(0, requeryRequests);
            Assert.Empty(requested);

            editor = TextEditor("first");
            surface.Editor = editor;

            Assert.Equal(1, requeryRequests);
            var client = Assert.Single(requested);
            Assert.Same(surface.ImeClient, client);
            Assert.Equal("first", client.SurroundingText);

            surface.Editor = null;
            Assert.Equal(2, requeryRequests);
            Assert.Single(requested);
            Assert.Null(RaiseClientRequest(surface));
        }
        finally
        {
            window.Close();
            editor?.Dispose();
        }
    }

    [AvaloniaFact]
    public void PointerPressOnEditableEditorRequestsInputPaneActivation()
    {
        var editor = TextEditor("abc", 0);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            var client = Assert.IsType<EditorImeClient>(surface.ImeClient);
            int activationRequests = 0;
            client.InputPaneActivationRequested += (_, _) => activationRequests++;

            InputTestSupport.FocusSurface(surface);
            Assert.Equal(0, activationRequests);

            surface.UpdateLayout();
            var line = Assert.IsType<RichTextLine>(
                surface.FindLine(InputTestSupport.BlockAt(editor, 0)));
            var point = InputTestSupport.SurfacePoint(
                surface,
                line,
                new Point(line.Bounds.Width * 0.5, line.Bounds.Height * 0.5));
            var windowPoint = surface.TranslatePoint(point, window);
            Assert.True(windowPoint.HasValue);

            InputTestSupport.Click(window, windowPoint!.Value);
            Assert.True(activationRequests > 0);

            int afterFirstPress = activationRequests;
            InputTestSupport.Click(window, windowPoint.Value);
            Assert.True(activationRequests > afterFirstPress);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TouchTapOnEditableEditorRequestsInputPaneActivation()
    {
        var editor = TextEditor("abc", 0);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            var client = Assert.IsType<EditorImeClient>(surface.ImeClient);
            int activationRequests = 0;
            client.InputPaneActivationRequested += (_, _) => activationRequests++;

            surface.UpdateLayout();
            var line = Assert.IsType<RichTextLine>(
                surface.FindLine(InputTestSupport.BlockAt(editor, 0)));
            var point = InputTestSupport.SurfacePoint(
                surface,
                line,
                new Point(line.Bounds.Width * 0.5, line.Bounds.Height * 0.5));
            var windowPoint = surface.TranslatePoint(point, window);
            Assert.True(windowPoint.HasValue);

            using var touch = window.TouchBegin(windowPoint!.Value, RawInputModifiers.None);
            Assert.True(surface.IsFocused);
            Assert.True(activationRequests > 0);
            window.TouchEnd(touch, windowPoint.Value, RawInputModifiers.None);

            Assert.NotNull(editor.Selection);
            Assert.True(editor.Selection!.IsCollapsed);
            Assert.True(activationRequests > 0);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void PointerPressOnReadOnlyEditorDoesNotRequestInputPaneActivation()
    {
        var editor = TextEditor("abc", 0);
        editor.IsEditable = false;
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            var client = Assert.IsType<EditorImeClient>(surface.ImeClient);
            int activationRequests = 0;
            client.InputPaneActivationRequested += (_, _) => activationRequests++;

            surface.UpdateLayout();
            var line = Assert.IsType<RichTextLine>(
                surface.FindLine(InputTestSupport.BlockAt(editor, 0)));
            var point = InputTestSupport.SurfacePoint(
                surface,
                line,
                new Point(line.Bounds.Width * 0.5, line.Bounds.Height * 0.5));
            var windowPoint = surface.TranslatePoint(point, window);
            Assert.True(windowPoint.HasValue);

            InputTestSupport.Click(window, windowPoint!.Value);

            Assert.True(surface.IsFocused);
            Assert.Equal(0, activationRequests);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void SurroundingTextAndSelectionReflectMultiBlockDocumentAndMoveSelection()
    {
        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(
                BlockTestSupport.TextBlock(BlockTypes.Paragraph, "ab"),
                BlockTestSupport.TextBlock(BlockTypes.Paragraph, "cd")),
            new NodePath(0),
            1);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            var client = FocusAndGetClient(surface);

            Assert.Equal("ab\ncd", client.SurroundingText);
            Assert.Equal(new TextSelection(1, 1), client.Selection);

            client.Selection = new TextSelection(1, 4);

            Assert.Equal(new TextSelection(1, 4), client.Selection);
            var crossBlock = Assert.IsType<DocumentSelection>(editor.Selection);
            Assert.Equal(new DocumentPosition(new NodePath(0), 1), crossBlock.Start);
            Assert.Equal(new DocumentPosition(new NodePath(1), 1), crossBlock.End);

            client.Selection = new TextSelection(4, 1);
            Assert.Equal(new TextSelection(1, 4), client.Selection);

            client.Selection = new TextSelection(-4, 99);
            Assert.Equal(new TextSelection(0, 5), client.Selection);
            var clamped = Assert.IsType<DocumentSelection>(editor.Selection);
            Assert.Equal(new DocumentPosition(new NodePath(0), 0), clamped.Start);
            Assert.Equal(new DocumentPosition(new NodePath(1), 2), clamped.End);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void PreeditSequenceCommitsAsSingleUndoStepAndRedoRestores()
    {
        var editor = TextEditor(string.Empty, 0);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            var client = FocusAndGetClient(surface);

            client.SetPreeditText("n");
            Assert.Equal("n", editor.Input.Text);
            Assert.True(editor.Input.IsComposing);
            Assert.Equal(new CompositionRange(new NodePath(0), 0, 1), editor.State.Composition);

            client.SetPreeditText("ni");
            Assert.Equal("ni", editor.Input.Text);
            Assert.Equal(new CompositionRange(new NodePath(0), 0, 2), editor.State.Composition);

            client.SetPreeditText("你");
            Assert.Equal("你", editor.Input.Text);
            Assert.Equal(new CompositionRange(new NodePath(0), 0, 1), editor.State.Composition);
            Assert.Equal(new TextSelection(1, 1), client.Selection);
            Assert.Equal(1, editor.State.History.UndoCount);

            client.SetPreeditText(null);

            Assert.Equal("你", InputTestSupport.TextOf(editor, 0));
            Assert.False(editor.Input.IsComposing);
            Assert.Null(editor.State.Composition);
            Assert.Equal(new DocumentSelection(new DocumentPosition(new NodePath(0), 1), new DocumentPosition(new NodePath(0), 1)), editor.Selection);
            Assert.Equal(1, InputTestSupport.BlockAt(editor, 0).CaretOffset);
            Assert.Equal(1, editor.State.History.UndoCount);

            Assert.True(editor.State.Undo());
            Assert.Equal(string.Empty, InputTestSupport.TextOf(editor, 0));
            Assert.Equal(new TextSelection(0, 0), client.Selection);
            Assert.False(editor.State.CanUndo);
            Assert.True(editor.State.CanRedo);

            Assert.True(editor.State.Redo());
            Assert.Equal("你", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(new TextSelection(1, 1), client.Selection);
            Assert.Equal(new DocumentPosition(new NodePath(0), 1), Assert.IsType<DocumentSelection>(editor.Selection).Start);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void PreeditOverSelectionReplacesSelectionAndCommitKeepsResult()
    {
        var originalSelection = new DocumentSelection(new NodePath(0), 1, 4);
        var editor = new EditorViewModel(
            new EditorState(
                BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, "Hello")),
                originalSelection));
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            var client = FocusAndGetClient(surface);

            client.SetPreeditText("你");

            Assert.Equal("H你o", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(new CompositionRange(new NodePath(0), 1, 1), editor.State.Composition);
            Assert.Equal(new TextSelection(2, 2), client.Selection);
            Assert.Equal(1, editor.State.History.UndoCount);

            client.SetPreeditText(null);

            Assert.Equal("H你o", InputTestSupport.TextOf(editor, 0));
            Assert.False(editor.Input.IsComposing);
            Assert.Null(editor.State.Composition);
            Assert.Equal(new DocumentSelection(new DocumentPosition(new NodePath(0), 2), new DocumentPosition(new NodePath(0), 2)), editor.Selection);
            Assert.Equal(1, editor.State.History.UndoCount);

            Assert.True(editor.State.Undo());
            Assert.Equal("Hello", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(originalSelection, editor.Selection);
            Assert.Equal(new TextSelection(1, 4), client.Selection);
            Assert.False(editor.State.CanUndo);

            Assert.True(editor.State.Redo());
            Assert.Equal("H你o", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(new TextSelection(2, 2), client.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ResetRequestedCancelsCompositionWithoutLeavingHistory()
    {
        var originalSelection = new DocumentSelection(new NodePath(0), 1, 4);
        var editor = new EditorViewModel(
            new EditorState(
                BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, "Hello")),
                originalSelection));
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            var client = FocusAndGetClient(surface);
            int resetRequests = 0;
            client.ResetRequested += (_, _) => resetRequests++;

            client.SetPreeditText("n");
            Assert.Equal("Hno", InputTestSupport.TextOf(editor, 0));
            Assert.True(editor.Input.IsComposing);
            Assert.Equal(1, editor.State.History.UndoCount);

            client.RaiseResetRequest();

            Assert.Equal(1, resetRequests);
            Assert.Equal("Hello", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(originalSelection, editor.Selection);
            Assert.Equal(new TextSelection(1, 4), client.Selection);
            Assert.False(editor.Input.IsComposing);
            Assert.Null(editor.State.Composition);
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.False(editor.State.CanUndo);
            Assert.False(editor.State.CanRedo);
            Assert.False(editor.State.History.IsGroupOpen);

            client.RaiseResetRequest();
            Assert.Equal(2, resetRequests);
            Assert.Equal("Hello", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(0, editor.State.History.UndoCount);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void PreeditUpdatesViewModelAndRichTextLineCompositionOverlay()
    {
        var editor = TextEditor("abc", 1);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            var client = FocusAndGetClient(surface);
            var block = InputTestSupport.BlockAt(editor, 0);
            var line = Assert.IsType<RichTextLine>(surface.FindLine(block));

            client.SetPreeditText("ni");
            surface.UpdateLayout();

            Assert.Equal("anibc", block.Content.Text);
            Assert.Equal(new CompositionRange(new NodePath(0), 1, 2), editor.State.Composition);
            Assert.Equal(1, block.CompositionStart);
            Assert.Equal(2, block.CompositionLength);
            Assert.Equal(1, line.CompositionStart);
            Assert.Equal(2, line.CompositionLength);
            Assert.Equal(3, block.CaretOffset);
            Assert.Equal(3, line.CaretOffset);

            client.SetPreeditText(null);
            surface.UpdateLayout();

            Assert.Equal("anibc", block.Content.Text);
            Assert.Null(editor.State.Composition);
            Assert.Equal(-1, block.CompositionStart);
            Assert.Equal(0, block.CompositionLength);
            Assert.Equal(-1, line.CompositionStart);
            Assert.Equal(0, line.CompositionLength);
            Assert.Equal(3, block.CaretOffset);
            Assert.Equal(3, line.CaretOffset);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void FocusLossCommitsPreeditAndEmptyPreeditWithoutCompositionIsNoOp()
    {
        var editor = TextEditor("ab", 1);
        var surface = new EditorSurface { Editor = editor };
        var other = new Button { Content = "focus target", Width = 100, Height = 30 };
        var grid = new Grid();
        grid.Children.Add(surface);
        grid.Children.Add(other);
        var window = new Window
        {
            Width = 800,
            Height = 600,
            Content = grid,
        };
        TestThemeSupport.ApplyTheme(window);
        window.Show();
        surface.UpdateLayout();
        try
        {
            InputTestSupport.FocusSurface(surface);
            var client = Assert.IsType<EditorImeClient>(surface.ImeClient);

            client.SetPreeditText("ni");
            Assert.Equal("anib", InputTestSupport.TextOf(editor, 0));
            Assert.True(editor.Input.IsComposing);

            Assert.True(other.Focus());
            Assert.True(other.IsFocused);
            Assert.False(surface.IsFocused);

            Assert.Equal("anib", InputTestSupport.TextOf(editor, 0));
            Assert.False(editor.Input.IsComposing);
            Assert.Null(editor.State.Composition);
            Assert.Equal(
                new DocumentSelection(new DocumentPosition(new NodePath(0), 3), new DocumentPosition(new NodePath(0), 3)),
                editor.Selection);
            Assert.Equal(1, editor.State.History.UndoCount);

            int surroundingEvents = 0;
            int selectionEvents = 0;
            int cursorEvents = 0;
            client.SurroundingTextChanged += (_, _) => surroundingEvents++;
            client.SelectionChanged += (_, _) => selectionEvents++;
            client.CursorRectangleChanged += (_, _) => cursorEvents++;

            client.SetPreeditText(null);
            client.SetPreeditText(string.Empty);

            Assert.Equal("anib", InputTestSupport.TextOf(editor, 0));
            Assert.False(editor.Input.IsComposing);
            Assert.Null(editor.State.Composition);
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.Equal(0, surroundingEvents);
            Assert.Equal(0, selectionEvents);
            Assert.Equal(0, cursorEvents);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void TextInputWhileComposingReplacesPreeditWithIncomingText()
    {
        var editor = TextEditor(string.Empty, 0);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            var client = FocusAndGetClient(surface);

            client.SetPreeditText("ni");
            Assert.Equal("ni", InputTestSupport.TextOf(editor, 0));
            Assert.True(editor.Input.IsComposing);

            InputTestSupport.TypeText(window, "你");

            Assert.Equal("你", InputTestSupport.TextOf(editor, 0));
            Assert.False(editor.Input.IsComposing);
            Assert.Null(editor.State.Composition);
            Assert.Equal(
                new DocumentSelection(new DocumentPosition(new NodePath(0), 1), new DocumentPosition(new NodePath(0), 1)),
                editor.Selection);
            Assert.Equal(1, editor.State.History.UndoCount);

            Assert.True(editor.State.Undo());
            Assert.Equal(string.Empty, InputTestSupport.TextOf(editor, 0));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DuplicateTextInputAfterEmptyPreeditCommitIsIgnoredOnce()
    {
        var editor = TextEditor(string.Empty, 0);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            var client = FocusAndGetClient(surface);

            client.SetPreeditText("你");
            client.SetPreeditText(null);
            Assert.Equal("你", InputTestSupport.TextOf(editor, 0));
            Assert.False(editor.Input.IsComposing);
            Assert.Equal(1, editor.State.History.UndoCount);

            InputTestSupport.TypeText(window, "你");

            Assert.Equal("你", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(new TextSelection(1, 1), client.Selection);
            Assert.Equal(1, editor.State.History.UndoCount);

            InputTestSupport.TypeText(window, "好");

            Assert.Equal("你好", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(new TextSelection(2, 2), client.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CursorRectangleUpdatesAndRaisesEventsForSelectionPreeditAndScroll()
    {
        var nodes = new List<Node>();
        for (var i = 0; i < 60; i++)
        {
            nodes.Add(BlockTestSupport.TextBlock(BlockTypes.Paragraph, $"line {i}"));
        }

        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(nodes.ToArray()),
            new NodePath(0),
            2);
        var (window, surface) = InputTestSupport.ShowEditor(editor, width: 500, height: 220);
        try
        {
            var client = FocusAndGetClient(surface);
            surface.UpdateLayout();
            int selectionEvents = 0;
            int surroundingEvents = 0;
            int cursorEvents = 0;
            client.SelectionChanged += (_, _) => selectionEvents++;
            client.SurroundingTextChanged += (_, _) => surroundingEvents++;
            client.CursorRectangleChanged += (_, _) => cursorEvents++;

            var firstBlock = InputTestSupport.BlockAt(editor, 0);
            Assert.True(surface.TryGetCaretRect(firstBlock, 2, out var expectedCaret));
            var initial = client.CursorRectangle;
            Assert.True(initial.Width > 0);
            Assert.True(initial.Height > 0);
            Assert.Equal(expectedCaret, initial);

            editor.SetSelection(new DocumentSelection(new NodePath(0), 1, 4));
            var selected = client.CursorRectangle;
            Assert.True(selected.Width > 0);
            Assert.True(selected.Height > 0);
            Assert.True(selectionEvents > 0);
            Assert.True(cursorEvents > 0);
            Assert.Equal(0, surroundingEvents);

            int beforePreeditSelection = selectionEvents;
            int beforePreeditSurrounding = surroundingEvents;
            int beforePreeditCursor = cursorEvents;
            client.SetPreeditText("x");
            Assert.True(selectionEvents > beforePreeditSelection);
            Assert.True(surroundingEvents > beforePreeditSurrounding);
            Assert.True(cursorEvents > beforePreeditCursor);
            var composed = client.CursorRectangle;
            Assert.True(composed.Width > 0);
            Assert.True(composed.Height > 0);
            client.SetPreeditText(null);

            var scrollViewer = Assert.IsType<ScrollViewer>(surface.ScrollViewer);
            Assert.True(scrollViewer.Extent.Height > scrollViewer.Viewport.Height);
            var beforeScroll = client.CursorRectangle;
            int beforeScrollCursor = cursorEvents;
            double maxOffset = scrollViewer.Extent.Height - scrollViewer.Viewport.Height;
            scrollViewer.Offset = new Vector(scrollViewer.Offset.X, Math.Min(40, maxOffset));
            surface.UpdateLayout();
            Dispatcher.UIThread.RunJobs();

            var afterScroll = client.CursorRectangle;
            Assert.NotEqual(beforeScroll.Y, afterScroll.Y);
            Assert.True(afterScroll.Width > 0);
            Assert.True(afterScroll.Height > 0);
            Assert.True(cursorEvents > beforeScrollCursor);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void NullEditorAndReadOnlyEditorAreSafeForImeOperations()
    {
        var surface = new EditorSurface();
        var window = TestThemeSupport.ShowSurface(surface);
        try
        {
            InputTestSupport.FocusSurface(surface);
            var nullClient = Assert.IsType<EditorImeClient>(surface.ImeClient);

            Assert.Same(surface, nullClient.TextViewVisual);
            Assert.Equal(string.Empty, nullClient.SurroundingText);
            Assert.Equal(default(TextSelection), nullClient.Selection);
            var fallback = nullClient.CursorRectangle;
            Assert.True(fallback.Width > 0);
            Assert.True(fallback.Height > 0);

            nullClient.SetPreeditText("x");
            nullClient.SetPreeditText(null);
            nullClient.Selection = new TextSelection(0, 1);
            nullClient.ExecuteContextMenuAction(ContextMenuAction.SelectAll);
            nullClient.ExecuteContextMenuAction(ContextMenuAction.Copy);
            nullClient.ExecuteContextMenuAction(ContextMenuAction.Cut);
            nullClient.ExecuteContextMenuAction(ContextMenuAction.Paste);
        }
        finally
        {
            window.Close();
        }

        var readOnlyEditor = TextEditor("hello", 1);
        readOnlyEditor.IsEditable = false;
        var (readOnlyWindow, readOnlySurface) = InputTestSupport.ShowEditor(readOnlyEditor);
        try
        {
            var client = FocusAndGetClient(readOnlySurface);
            var selectionBefore = client.Selection;

            client.SetPreeditText("x");
            client.SetPreeditText(null);
            client.Selection = new TextSelection(0, 3);

            Assert.Equal("hello", InputTestSupport.TextOf(readOnlyEditor, 0));
            Assert.False(readOnlyEditor.Input.IsComposing);
            Assert.Null(readOnlyEditor.State.Composition);
            Assert.Equal(selectionBefore, client.Selection);
            Assert.Equal(
                new DocumentSelection(new DocumentPosition(new NodePath(0), 1), new DocumentPosition(new NodePath(0), 1)),
                readOnlyEditor.Selection);
            Assert.Equal(0, readOnlyEditor.State.History.UndoCount);
        }
        finally
        {
            readOnlyWindow.Close();
            readOnlyEditor.Dispose();
        }
    }

    [AvaloniaFact]
    public void SelectionWritesAreIgnoredDuringCompositionAndExternalSelectionRaisesEvents()
    {
        var editor = TextEditor("hello", 1);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            var client = FocusAndGetClient(surface);
            int selectionEvents = 0;
            int cursorEvents = 0;
            client.SelectionChanged += (_, _) => selectionEvents++;
            client.CursorRectangleChanged += (_, _) => cursorEvents++;

            client.Selection = new TextSelection(1, 3);
            Assert.Equal(new TextSelection(1, 3), client.Selection);
            Assert.True(selectionEvents > 0);
            Assert.True(cursorEvents > 0);

            client.SetPreeditText("你");
            Assert.Equal("h你lo", InputTestSupport.TextOf(editor, 0));
            Assert.True(editor.Input.IsComposing);
            var composingSelection = client.Selection;

            client.Selection = new TextSelection(0, 1);

            Assert.Equal(composingSelection, client.Selection);
            Assert.Equal("h你lo", InputTestSupport.TextOf(editor, 0));
            Assert.True(editor.Input.IsComposing);
            Assert.Equal(new CompositionRange(new NodePath(0), 1, 1), editor.State.Composition);

            client.SetPreeditText(null);
            Assert.Equal("h你lo", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(new TextSelection(2, 2), client.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ReplacingEditorRebindsImeClientAndStopsOldStateNotifications()
    {
        var first = TextEditor("first", 0);
        var second = TextEditor("second", 0);
        var (window, surface) = InputTestSupport.ShowEditor(first);
        try
        {
            var client = FocusAndGetClient(surface);
            int selectionEvents = 0;
            client.SelectionChanged += (_, _) => selectionEvents++;

            first.SetSelection(new DocumentSelection(new NodePath(0), 0, 2));
            int afterFirstEdit = selectionEvents;
            Assert.True(afterFirstEdit > 0);

            surface.Editor = second;

            Assert.Same(client, surface.ImeClient);
            Assert.Equal("second", client.SurroundingText);
            Assert.Equal(new TextSelection(0, 0), client.Selection);
            int afterSwitch = selectionEvents;

            first.SetSelection(new DocumentSelection(new NodePath(0), 0, 1));
            Assert.Equal(afterSwitch, selectionEvents);
            Assert.Equal("second", client.SurroundingText);

            second.SetSelection(new DocumentSelection(new NodePath(0), 0, 3));
            Assert.True(selectionEvents > afterSwitch);
            Assert.Equal(new TextSelection(0, 3), client.Selection);
        }
        finally
        {
            window.Close();
            first.Dispose();
            second.Dispose();
        }
    }

    [AvaloniaFact]
    public void DetachingSurfaceReleasesImeClientAndCommitsActivePreedit()
    {
        var editor = TextEditor("ab", 1);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        EditorImeClient? client = null;
        try
        {
            client = FocusAndGetClient(surface);
            int selectionEvents = 0;
            client.SelectionChanged += (_, _) => selectionEvents++;

            client.SetPreeditText("ni");
            Assert.Equal("anib", InputTestSupport.TextOf(editor, 0));
            Assert.True(editor.Input.IsComposing);

            window.Close();

            Assert.Null(surface.ImeClient);
            Assert.Equal("anib", InputTestSupport.TextOf(editor, 0));
            Assert.False(editor.Input.IsComposing);
            Assert.Null(editor.State.Composition);
            Assert.Equal(1, editor.State.History.UndoCount);
            int afterDetach = selectionEvents;

            editor.SetSelection(new DocumentSelection(new NodePath(0), 0, 1));
            Assert.Equal(afterDetach, selectionEvents);

            Assert.Equal(string.Empty, client.SurroundingText);
            Assert.Equal(default(TextSelection), client.Selection);
            client.SetPreeditText("x");
            Assert.Equal("anib", InputTestSupport.TextOf(editor, 0));
        }
        finally
        {
            if (window.IsVisible)
            {
                window.Close();
            }

            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void SetPreeditTextWithCursorPositionAppliesPreeditWithoutMovingCompositionCaret()
    {
        var editor = TextEditor(string.Empty, 0);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            var client = FocusAndGetClient(surface);

            client.SetPreeditText("ni", 1);
            Assert.Equal("ni", InputTestSupport.TextOf(editor, 0));
            Assert.True(editor.Input.IsComposing);
            Assert.Equal(new CompositionRange(new NodePath(0), 0, 2), editor.State.Composition);
            Assert.Equal(new TextSelection(2, 2), client.Selection);

            client.SetPreeditText("你", 0);
            Assert.Equal("你", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(new CompositionRange(new NodePath(0), 0, 1), editor.State.Composition);
            Assert.Equal(new TextSelection(1, 1), client.Selection);

            client.SetPreeditText(null, null);
            Assert.Equal("你", InputTestSupport.TextOf(editor, 0));
            Assert.False(editor.Input.IsComposing);
            Assert.Null(editor.State.Composition);
            Assert.Equal(new TextSelection(1, 1), client.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}
