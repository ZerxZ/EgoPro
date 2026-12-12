using EgoGui.Designer;
using EgoGui.Markup;
using Xunit;

namespace EgoGui.Core.Tests;

public sealed class EgoDesignerDocumentTests
{
    [Fact]
    public void SaveAndLoad_RetainsBindingsStylesAndEscapedText()
    {
        var document = new EgoDesignerDocument();
        document.LoadFromEgox("""
            <component name="Sample" namespace="Demo.Views" props="string title, float ratio">
              <column id="root" class="stack" style="gap: 8px">
                <span id="label">{title}</span>
                <progress value="{ratio}" />
                <img src="{portrait}"/>
                <button id="submit" on:click="{confirm}" hint="A &amp; B">等级 &lt; 5</button>
              </column>
              <style scoped>
                .stack > button:hover { color: #112233; }
              </style>
            </component>
            """);

        var saved = document.SaveToEgox();
        var blueprint = EgoMarkupParser.ParseEgox(saved);
        Assert.Equal("Sample", blueprint.Name);
        Assert.Equal("Demo.Views", blueprint.Namespace);
        Assert.Equal("float", blueprint.Props[1].TypeName);
        Assert.Equal("stack", Assert.Single(blueprint.Root.Classes));
        Assert.Equal("8px", blueprint.Root.InlineStyles["gap"]);
        Assert.Equal("title", blueprint.Root.Children[0].TextBinding);
        Assert.Equal("ratio", blueprint.Root.Children[1].ValueBinding);
        Assert.Equal("portrait", blueprint.Root.Children[2].Source);
        var button = blueprint.Root.Children[3];
        Assert.Equal("confirm", button.OnClick);
        Assert.Equal("A & B", button.Attributes["hint"]);
        Assert.Equal("等级 < 5", button.Text);
        var style = Assert.Single(blueprint.Styles);
        Assert.Equal(".stack > button", style.Selector);
        Assert.Equal("hover", style.PseudoClass);
        Assert.Equal("#112233", style.Declarations["color"]);
        Assert.Equal(saved, EgoMarkupWriter.WriteEgox(blueprint));
    }

    [Fact]
    public void UndoRedo_RestoresSelectionAndKeepsHistoryAfterInvalidLoad()
    {
        var document = new EgoDesignerDocument();
        var node = document.AddFromPalette("button", "A < B & C");
        document.SetSelectedTextBinding("title");
        Assert.True(document.Undo());
        Assert.Equal(node.Id, document.SelectedNode.Id);
        Assert.Equal("A < B & C", document.SelectedNode.Text);
        Assert.Throws<System.Xml.XmlException>(() => document.LoadFromEgox("<div>"));
        Assert.True(document.Redo());
        Assert.Equal("title", document.SelectedNode.TextBinding);
    }
}
