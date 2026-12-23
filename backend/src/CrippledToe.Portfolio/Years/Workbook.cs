using System.Globalization;
using System.IO.Compression;
using System.Xml;

namespace CrippledToe.Portfolio.Years;

/// <summary>How a cell looks; the value is the position in the workbook's list of styles.</summary>
internal enum CellStyle
{
    Plain,
    Heading,
    Euro,
    Amount,
    Moment,
    Wrapped,
}

/// <param name="Value">Text, a decimal or a DateTime; null leaves the cell empty.</param>
internal readonly record struct Cell(object? Value, CellStyle Style = CellStyle.Plain);

/// <param name="ColumnWidths">In characters, from the first column on.</param>
internal sealed record Sheet(string Name, IReadOnlyList<int> ColumnWidths, IReadOnlyList<IReadOnlyList<Cell>> Rows);

/// <summary>
/// Writes a small Excel workbook. Excel rather than CSV, because a Dutch Excel reads the commas and dots of a CSV differently.
/// Text is stored as text, so nothing an exchange sends can become a formula.
/// </summary>
internal static class Workbook
{
    private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Relations = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string PackageRelations = "http://schemas.openxmlformats.org/package/2006/relationships";
    private const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml";

    private const string Styles = $"""
        <styleSheet xmlns="{Main}">
        <numFmts count="3">
        <numFmt numFmtId="164" formatCode="&quot;€&quot;#,##0.00"/>
        <numFmt numFmtId="165" formatCode="#,##0.########"/>
        <numFmt numFmtId="166" formatCode="yyyy\-mm\-dd\ hh:mm"/>
        </numFmts>
        <fonts count="2"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="11"/><name val="Calibri"/></font></fonts>
        <fills count="2"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill></fills>
        <borders count="1"><border/></borders>
        <cellStyleXfs count="1"><xf/></cellStyleXfs>
        <cellXfs count="6">
        <xf/>
        <xf fontId="1" applyFont="1"/>
        <xf numFmtId="164" applyNumberFormat="1"/>
        <xf numFmtId="165" applyNumberFormat="1"/>
        <xf numFmtId="166" applyNumberFormat="1"/>
        <xf applyAlignment="1"><alignment vertical="top" wrapText="1"/></xf>
        </cellXfs>
        <cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles>
        </styleSheet>
        """;

    public static byte[] Write(IReadOnlyList<Sheet> sheets)
    {
        var numbers = Enumerable.Range(1, sheets.Count).ToList();
        using var file = new MemoryStream();
        using (var zip = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
        {
            AddText(zip, "[Content_Types].xml", $"""
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                <Override PartName="/xl/workbook.xml" ContentType="{ContentType}.sheet.main+xml"/>
                <Override PartName="/xl/styles.xml" ContentType="{ContentType}.styles+xml"/>
                {string.Concat(numbers.Select(n => $"""<Override PartName="/xl/worksheets/sheet{n}.xml" ContentType="{ContentType}.worksheet+xml"/>"""))}
                </Types>
                """);
            AddText(zip, "_rels/.rels", $"""
                <Relationships xmlns="{PackageRelations}"><Relationship Id="r1" Type="{Relations}/officeDocument" Target="xl/workbook.xml"/></Relationships>
                """);
            AddText(zip, "xl/_rels/workbook.xml.rels", $"""
                <Relationships xmlns="{PackageRelations}">
                {string.Concat(numbers.Select(n => $"""<Relationship Id="s{n}" Type="{Relations}/worksheet" Target="worksheets/sheet{n}.xml"/>"""))}
                <Relationship Id="styles" Type="{Relations}/styles" Target="styles.xml"/>
                </Relationships>
                """);
            AddText(zip, "xl/workbook.xml", $"""
                <workbook xmlns="{Main}" xmlns:r="{Relations}"><sheets>
                {string.Concat(sheets.Select((s, i) => $"""<sheet name="{s.Name}" sheetId="{i + 1}" r:id="s{i + 1}"/>"""))}
                </sheets></workbook>
                """);
            AddText(zip, "xl/styles.xml", Styles);
            foreach (var (index, sheet) in sheets.Index()) AddSheet(zip, $"xl/worksheets/sheet{index + 1}.xml", sheet);
        }
        return file.ToArray();
    }

    private static void AddText(ZipArchive zip, string path, string xml)
    {
        using var writer = new StreamWriter(zip.CreateEntry(path).Open());
        writer.Write(xml);
    }

    private static void AddSheet(ZipArchive zip, string path, Sheet sheet)
    {
        using var stream = zip.CreateEntry(path).Open();
        using var xml = XmlWriter.Create(stream);
        xml.WriteStartElement("worksheet", Main);
        xml.WriteStartElement("cols", Main);
        foreach (var (index, width) in sheet.ColumnWidths.Index())
        {
            var column = Number(index + 1);
            xml.WriteStartElement("col", Main);
            xml.WriteAttributeString("min", column);
            xml.WriteAttributeString("max", column);
            xml.WriteAttributeString("width", Number(width));
            xml.WriteAttributeString("customWidth", "1");
            xml.WriteEndElement();
        }
        xml.WriteEndElement();
        xml.WriteStartElement("sheetData", Main);
        foreach (var (index, row) in sheet.Rows.Index())
        {
            xml.WriteStartElement("row", Main);
            xml.WriteAttributeString("r", Number(index + 1));
            foreach (var (column, cell) in row.Index()) AddCell(xml, $"{(char)('A' + column)}{Number(index + 1)}", cell);
            xml.WriteEndElement();
        }
        xml.WriteEndElement();
        xml.WriteEndElement();
    }

    private static void AddCell(XmlWriter xml, string position, Cell cell)
    {
        if (cell.Value is null) return;
        xml.WriteStartElement("c", Main);
        xml.WriteAttributeString("r", position);
        xml.WriteAttributeString("s", Number((int)cell.Style));
        if (cell.Value is string text)
        {
            xml.WriteAttributeString("t", "inlineStr");
            xml.WriteStartElement("is", Main);
            xml.WriteElementString("t", Main, string.Concat(text.Where(XmlConvert.IsXmlChar)));
            xml.WriteEndElement();
        }
        else
        {
            var number = cell.Value is DateTime moment ? (decimal)moment.ToOADate() : (decimal)cell.Value;
            xml.WriteElementString("v", Main, number.ToString(CultureInfo.InvariantCulture));
        }
        xml.WriteEndElement();
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
