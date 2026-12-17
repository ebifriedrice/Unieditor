using Unieditor.Core.Documents;
using Unieditor.Core.Text;
using Unieditor.Demo;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class DemoViewModelTests
{
    [Fact]
    public void DemoStartsWithQuietStatusAndVisibilityFollowsStatusChanges()
    {
        var model = new DemoViewModel();
        try
        {
            Assert.Equal(string.Empty, model.Status);
            Assert.False(model.HasStatus);

            var changed = new List<string?>();
            model.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

            model.NewDocument();
            Assert.Contains("New", model.Status);
            Assert.True(model.HasStatus);
            Assert.Contains(nameof(DemoViewModel.Status), changed);
            Assert.Contains(nameof(DemoViewModel.HasStatus), changed);

            changed.Clear();
            model.ResetSample();
            Assert.Contains("restored", model.Status);
            Assert.True(model.HasStatus);

            model.Status = string.Empty;
            Assert.False(model.HasStatus);
        }
        finally
        {
            model.Dispose();
        }
    }

    [Fact]
    public void DemoFullWidthActionLabelTracksToggleAndDocumentReset()
    {
        var model = new DemoViewModel();
        try
        {
            var changed = new List<string?>();
            model.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

            Assert.False(model.Editor.IsFullWidth);
            Assert.Equal("Full width", model.FullWidthActionLabel);

            Assert.True(model.ToggleFullWidth());
            Assert.True(model.Editor.IsFullWidth);
            Assert.Equal("Default width", model.FullWidthActionLabel);
            Assert.Contains(nameof(DemoViewModel.FullWidthActionLabel), changed);
            Assert.True(model.Editor.State.Document.Root.Attributes.GetBool(AttributeKeys.FullWidth));

            changed.Clear();
            model.ResetSample();
            Assert.False(model.Editor.IsFullWidth);
            Assert.Equal("Full width", model.FullWidthActionLabel);
            Assert.Contains(nameof(DemoViewModel.FullWidthActionLabel), changed);

            changed.Clear();
            var wideDocument = new Document(new Node(
                BlockTypes.Page,
                Attributes.Empty.Set(AttributeKeys.FullWidth, AttributeValue.From(true)),
                children: [new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("Wide"))]));
            model.Editor.ReplaceDocument(wideDocument);
            Assert.True(model.Editor.IsFullWidth);
            Assert.Equal("Default width", model.FullWidthActionLabel);
            Assert.Contains(nameof(DemoViewModel.FullWidthActionLabel), changed);
        }
        finally
        {
            model.Dispose();
        }
    }
}
