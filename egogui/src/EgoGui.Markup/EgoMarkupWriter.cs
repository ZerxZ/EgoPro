using System.Text;
using System.Xml;

namespace EgoGui.Markup;

/// <summary>将设计器和运行时共用的蓝图保存为可重新读取的 .egox 文档。</summary>
public static class EgoMarkupWriter
{
    public static string WriteEgox(EgoUiBlueprint blueprint)
    {
        var buffer = new StringBuilder();
        using (var xml = XmlWriter.Create(buffer, new XmlWriterSettings { OmitXmlDeclaration = true, Indent = true }))
        {
            xml.WriteStartElement("component");
            xml.WriteAttributeString("name", blueprint.Name);
            if (!string.IsNullOrWhiteSpace(blueprint.Namespace))
                xml.WriteAttributeString("namespace", blueprint.Namespace);
            if (blueprint.Props.Count > 0)
                xml.WriteAttributeString("props", string.Join(", ", blueprint.Props.Select(p => $"{p.TypeName} {p.Name}")));

            WriteNode(xml, blueprint.Root);
            if (blueprint.Styles.Count > 0)
                WriteStyles(xml, blueprint.Styles);
            xml.WriteEndElement();
        }
        return buffer.ToString();
    }

    private static void WriteNode(XmlWriter xml, EgoBlueprintNode node)
    {
        xml.WriteStartElement(node.Tag);
        if (node.Id.Length > 0)
            xml.WriteAttributeString("id", node.Id);
        if (node.Classes.Count > 0)
            xml.WriteAttributeString("class", string.Join(' ', node.Classes));
        if (node.ValueBinding is { } value)
            xml.WriteAttributeString("value", $"{{{value}}}");
        if (node.Source is { } source)
            xml.WriteAttributeString("src", $"{{{source}}}");
        if (node.OnClick is { } action)
            xml.WriteAttributeString("onclick", $"{{{action}}}");
        if (node.InlineStyles.Count > 0)
            xml.WriteAttributeString("style", FormatDeclarations(node.InlineStyles));
        foreach (var (name, valueText) in node.Attributes)
            xml.WriteAttributeString(name, valueText);

        if (node.TextBinding is { } binding)
            xml.WriteString($"{{{binding}}}");
        else if (node.Text is { } text)
            xml.WriteString(text);
        foreach (var child in node.Children)
            WriteNode(xml, child);
        xml.WriteEndElement();
    }

    private static void WriteStyles(XmlWriter xml, List<EgoCssRule> styles)
    {
        // ParseEgox 在 XML 解析前提取样式块。CSS 选择器保留原始的 > 等字符。
        xml.WriteStartElement("style");
        foreach (var rule in styles)
        {
            string pseudo = string.IsNullOrEmpty(rule.PseudoClass) ? "" : ":" + rule.PseudoClass;
            xml.WriteRaw($"\n    {rule.Selector}{pseudo} {{ {FormatDeclarations(rule.Declarations)} }}");
        }
        xml.WriteRaw("\n  ");
        xml.WriteEndElement();
    }

    private static string FormatDeclarations(Dictionary<string, string> declarations) =>
        string.Join("; ", declarations.Select(pair => $"{pair.Key}: {pair.Value}"));
}
