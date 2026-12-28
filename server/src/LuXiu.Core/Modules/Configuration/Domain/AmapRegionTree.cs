using System.Security.Cryptography;
using System.Text;

namespace LuXiu.Core;

internal sealed record AmapDistrict(string Adcode, string Name, string Level, AmapDistrict[]? Districts)
{
    internal IEnumerable<AmapDistrict> Children => Districts ?? [];
}

/// <summary>按高德实际父子关系建树。直辖县和无区县的市允许省略中间层。</summary>
internal sealed class AmapRegionTree
{
    internal sealed record Node(string Code, string Name, string ShortName, string? Parent, int Level, int SortNo);
    internal sealed record City(string Code, string QueryCode);
    private readonly Dictionary<string, Node> nodes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> streetCounts = [];
    internal IReadOnlyCollection<Node> Nodes => nodes.Values;
    internal List<City> Cities { get; } = [];

    private static readonly HashSet<string> ProvincePrefixes =
        "11 12 13 14 15 21 22 23 31 32 33 34 35 36 37 41 42 43 44 45 46 50 51 52 53 54 61 62 63 64 65 71 81 82".Split().ToHashSet();

    internal static string[] Provinces(string[]? codes)
    {
        HashSet<string> selected = [];
        foreach (var code in codes ?? [])
        {
            if (code is not { Length: 2 or 6 } || code.Length == 6 && code[2..] != "0000" || !ProvincePrefixes.Contains(code[..2]))
                throw new Fault(ErrorCodes.FieldFormatInvalid, ("field", "provinceCodes"));
            selected.Add(code[..2] + "0000");
        }
        return selected.Order().ToArray();
    }

    internal AmapRegionTree(AmapDistrict country, string[] selected)
    {
        if (country.Level != "country") throw Invalid();
        foreach (var province in country.Children)
        {
            if (selected.Length != 0 && !selected.Contains(province.Adcode)) continue;
            if (province.Level != "province") throw Invalid();
            var top = Add(province, null);
            foreach (var city in province.Children)
            {
                if (city.Level is not ("district" or "city")) throw Invalid();
                // 同码直辖市使用市辖区编码建树，请求仍用上游原始编码。
                var code = city.Adcode == top.Code ? top.Code[..2] + "0100" : city.Adcode;
                var second = Add(city with { Adcode = code }, top);
                Cities.Add(new(second.Code, city.Adcode));
                foreach (var district in city.Children.Where(x => x.Level != "street"))
                {
                    if (district.Level != "district") throw Invalid();
                    if (district.Adcode != second.Code) Add(district, second);
                }
            }
        }
        if (nodes.Count == 0 || selected.Any(code => !nodes.TryGetValue(code, out var n) || n.Level != 1)) throw Invalid();
    }

    internal void AddStreets(City city, AmapDistrict result)
    {
        var second = nodes[city.Code];
        foreach (var child in result.Children.OrderBy(x => x.Name, StringComparer.Ordinal))
        {
            if (child.Level == "street") { Street(second, child); continue; }
            if (child.Level == "city" && child.Adcode == result.Adcode)
            {
                AddStreets(city, child);
                continue;
            }
            if (child.Level != "district") throw Invalid();
            var parent = second;
            if (child.Adcode != second.Code)
            {
                if (!nodes.TryGetValue(child.Adcode, out parent))
                    parent = Add(child, second);
                else if (parent.Parent != second.Code) throw Invalid();
            }
            foreach (var street in child.Children.OrderBy(x => x.Name, StringComparer.Ordinal)) Street(parent, street);
        }
    }

    private void Street(Node parent, AmapDistrict street)
    {
        if (street.Level != "street") throw Invalid();
        var name = ValidName(street.Name);
        // 街道沿用父级 adcode。使用规范化名称的摘要区分同区街道，不依赖响应顺序或坐标。
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(name));
        var code = parent.Code + "-s" + Convert.ToHexStringLower(hash.AsSpan(0, 10));
        if (nodes.TryGetValue(code, out var existing) && existing.Name == name && existing.Parent == parent.Code) return;
        var sort = streetCounts.GetValueOrDefault(parent.Code) + 1;
        streetCounts[parent.Code] = sort;
        Insert(code, name, street.Level, parent, sort);
    }

    private Node Add(AmapDistrict area, Node? parent)
    {
        if (area.Adcode is not { Length: 6 } code || !code.All(char.IsAsciiDigit)) throw Invalid();
        return Insert(code, ValidName(area.Name), area.Level, parent, int.Parse(code));
    }

    private Node Insert(string code, string name, string sourceLevel, Node? parent, int sort)
    {
        // 上级关系允许跳级，例如东莞市直接下辖街道，省直辖县直接隶属省。
        var level = sourceLevel switch
        {
            "province" => 1,
            "city" => 2,
            "district" => 3,
            "street" => 4,
            _ => throw Invalid()
        };
        var shortName = name;
        foreach (var suffix in Suffixes)
            if (name.Length > suffix.Length && name.EndsWith(suffix, StringComparison.Ordinal))
            {
                shortName = name[..^suffix.Length];
                break;
            }
        var row = new Node(code, name, shortName.Length <= 64 ? shortName : "", parent?.Code, level, sort);
        if (!nodes.TryAdd(code, row)) throw Invalid();
        return row;
    }

    private static readonly string[] Suffixes = ["壮族自治区", "回族自治区", "维吾尔自治区", "特别行政区", "自治区", "街道", "省", "市", "区", "县", "镇", "乡"];
    private static string ValidName(string value) => value?.Trim().Normalize() is { Length: > 0 and <= 100 } name &&
        !name.Any(char.IsControl) ? name : throw Invalid();
    private static Fault Invalid() => new(ErrorCodes.RegionAmapFailed);
}
