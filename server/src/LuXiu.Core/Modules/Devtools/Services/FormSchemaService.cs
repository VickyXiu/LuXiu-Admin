namespace LuXiu.Core;

/// <summary>表单结构管理。</summary>
public sealed class FormSchemaService(Access access)
{
    private Store Store => access.Current;

    /// <summary>查询表单列表。</summary>
    public Page<FormSchema> Forms(Query q) => q.Read(Store.Rows<FormSchema>()
        .WhereIF(q.Text != "", x => x.Name.Contains(q.Text) || x.Code.Contains(q.Text))
        .WhereIF(q.Status.HasValue, x => x.Status == q.Status));

    private static string ValidateSchema(string json) => Documents.Validate(json, "schemaJson", ValidSpans);

    private static bool ValidSpans(JsonElement schema)
    {
        if (schema.ValueKind != JsonValueKind.Array) return true;
        foreach (var field in schema.EnumerateArray())
        {
            if (field.ValueKind != JsonValueKind.Object) continue;
            // 与 OA 的 Web 反序列化保持相同的属性名匹配规则，逐项检查，避免重复属性覆盖非法值。
            foreach (var property in field.EnumerateObject())
            {
                if (!property.Name.Equals("span", StringComparison.OrdinalIgnoreCase)) continue;
                var value = property.Value;
                if (value.ValueKind == JsonValueKind.Null) continue;
                if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var span) || span is < 1 or > 24)
                    return false;
            }
        }
        return true;
    }

    /// <summary>校验并保存表单定义。</summary>
    public FormSchema SaveForm(long? id, FormInput input)
    {
        var row = id.HasValue ? Store.Get<FormSchema>(id.Value) : new FormSchema();
        row.Code = Key(input.Code);
        row.Name = Required(input.Name, 100);
        row.Status = Status(input.Status);
        row.SchemaJson = ValidateSchema(input.SchemaJson);
        return id.HasValue ? Store.Save(row, input.Version) : Store.Add(row);
    }

    /// <summary>发布当前表单。</summary>
    public FormSchema PublishForm(long id)
    {
        var row = Store.Get<FormSchema>(id);
        row.PublishedSchemaJson = ValidateSchema(row.SchemaJson);
        row.PublishedVersion++;
        return Store.Save(row, row.Version);
    }

    internal FormSchema Detail(long id) => Store.Get<FormSchema>(id);

    internal bool Delete(long id)
    {
        var row = Detail(id);
        row.Code = "deleted-" + id;
        Store.Remove(row);
        return true;
    }
}
