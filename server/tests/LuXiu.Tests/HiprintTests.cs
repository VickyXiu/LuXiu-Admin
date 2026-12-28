using System.Text.Json;
using Xunit;

public partial class ApiTests
{
    private static string Hiprint(params object[] printElements) => JsonSerializer.Serialize(new
    {
        panels = new[] { new { index = 0, width = 210, height = 297, paperHeader = 0, paperFooter = 800, printElements } }
    });

    private static object HiprintText(string field) => new
    {
        options = new { field, left = 10.5, top = 20, width = 120, height = 16 },
        printElementType = new { title = "文本", type = "text" }
    };

    [Fact]
    public async Task HiprintRejectsInvalidStructureExecutableOptionsAndExcessiveLayouts()
    {
        await NewOwner();
        const string path = "print-templates";
        static object Input(string layoutJson) =>
            new { code = "hiprint", name = "Invoice", paperSize = "A4", orientation = "PORTRAIT", status = 1, layoutJson };
        static object Element(object options, string type = "text") => new { printElementType = new { type }, options };
        var valid = Hiprint(HiprintText("buyer"));
        await Call(path, new { code = "missing", name = "Missing", layoutJson = valid, status = 1 }, 400);
        foreach (var layout in new[]
        {
            "[]", "{}", """{"elements":[]}""", """{"panels":[]}""", """{"panels":[{}]}""",
            """{"panels":[{"width":0,"height":297,"printElements":[]}]}""",
            """{"panels":[{"width":210,"height":297,"printElements":{} }]}""",
            """{"panels":[{"width":210,"width":1,"height":297,"printElements":[]}]}""",
            Hiprint(new { type = "text" }), Hiprint(Element(new { }, "html")),
            Hiprint(Element(new { title = "<script>alert(1)</script>" })),
            Hiprint(Element(new { columns = new[] { new[] { new { formatter = "function(){}" } } } }, "table")),
            Hiprint(Element(new { src = "javascript:alert(1)" }, "image")),
            Hiprint(Element(new { src = "https://example.invalid/banner" }, "image")),
            Hiprint(Element(new { field = "url" }, "image")),
            Hiprint(Element(new { field = "__proto__.name" })),
            Hiprint(Element(new { title = "java\nscript:alert(1)" })),
            Hiprint(Element(new { style = new { background = "url(//example.invalid)" } }))
        }) await Call(path, Input(layout), 400);

        var id = Id(await Call(path, Input(valid), 201));
        await Call($"{path}/{id}/preview", new { sampleData = new { nested = new { constructor = "x" } } }, 400);
        await Call($"{path}/{id}/preview", new { layoutJson = Hiprint(Element(new { styler = "bad" })) }, 400);
        await Call($"{path}/{id}/publish", method: "POST");
        await OverridePolicy("print.max_width", "210");
        await OverridePolicy("print.max_height", "297");
        await OverridePolicy("print.max_elements", "1");
        await OverridePolicy("print.max_text_length", "8");
        var panel = JsonDocument.Parse(valid).RootElement.GetProperty("panels")[0];
        foreach (var layout in new[] {
            valid.Replace("\"width\":210", "\"width\":211"),
            valid.Replace("\"height\":297", "\"height\":298"),
            JsonSerializer.Serialize(new { panels = new[] { panel, panel } }),
            Hiprint(Element(new { title = "123456789" }))
        }) await Call($"{path}/{id}/preview", new { layoutJson = layout }, 400);
        await Call($"{path}/{id}/preview", new { sampleData = new { buyer = "12345678" } });
        await Call($"{path}/{id}/preview", new { sampleData = new { buyer = "123456789" } }, 400);
        await OverridePolicy("print.max_width", "209");
        await Call($"{path}/{id}/publish", status: 400, method: "POST");
        await Call($"{path}/{id}/render", new { }, 400);
    }
}
