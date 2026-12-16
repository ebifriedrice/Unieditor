using Unieditor.Core.Documents;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class SampleDocumentTests
{
    [Fact]
    public void SampleDocumentCarriesPageTitleIconAndCoverAttributes()
    {
        var model = new Unieditor.Demo.DemoViewModel();
        try
        {
            Assert.Equal("Welcome to Unieditor", model.Editor.PageTitle);
            Assert.Equal("📔", model.Editor.PageIcon);
            Assert.Equal("violet", model.Editor.PageCover);
            Assert.True(model.Editor.HasPageIcon);
            Assert.True(model.Editor.HasPageCover);

            var root = model.Editor.State.Document.Root;
            Assert.Equal(BlockTypes.Page, root.Type);
            Assert.Equal("Welcome to Unieditor", root.Attributes.GetString(AttributeKeys.PageTitle));
            Assert.Equal("📔", root.Attributes.GetString(AttributeKeys.PageIcon));
            Assert.Equal("violet", root.Attributes.GetString(AttributeKeys.PageCover));

            var json = model.SaveJson();
            Assert.Contains("\"title\": \"Welcome to Unieditor\"", json);
            Assert.Contains("\"cover\": \"violet\"", json);
            Assert.Equal(
                "📔",
                DocumentJson.Deserialize(json).Root.Attributes.GetString(AttributeKeys.PageIcon));

            model.NewDocument();
            Assert.Equal(string.Empty, model.Editor.PageTitle);
            Assert.False(model.Editor.HasPageIcon);
            Assert.False(model.Editor.HasPageCover);

            Assert.True(model.LoadJson(json));
            Assert.Equal("Welcome to Unieditor", model.Editor.PageTitle);
            Assert.Equal("📔", model.Editor.PageIcon);
            Assert.Equal("violet", model.Editor.PageCover);
        }
        finally
        {
            model.Dispose();
        }
    }
}
