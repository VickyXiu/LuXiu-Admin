using LuXiu.Core;
using System.Text.Json.Nodes;
using Xunit;

public partial class ApiTests
{
    private const int BuiltInDictionaryCount = 81;
    private static readonly Dictionary<string, string> AdministrationOptions = new()
    {
        ["menu_scope"] = "COMMON PLATFORM",
        ["menu_type"] = "GROUP ROUTE BUTTON EXTERNAL REPORT",
        ["menu_open_mode"] = "NEW_WINDOW EMBED",
        ["dict_tag_type"] = "default primary success warning danger info",
        ["tenant_expiry_bucket"] = "EXPIRING_7D EXPIRING_30D EXPIRED UPDATED_TODAY",
        ["language_direction"] = "LTR RTL",
        ["parameter_value_type"] = "STRING NUMBER BOOLEAN JSON",
        ["auth_provider_type"] = "LDAP WECOM DINGTALK FEISHU OIDC",
        ["translation_target"] = "SysMenu SysDictType SysDictData SysErrorCode custom",
        ["region_level"] = "1 2 3 4",
        ["region_sync_level"] = "4 3",
        ["region_sync_scope"] = "false true",
        ["import_mode"] = "CREATE_ONLY UPSERT"
    };

    private static readonly Dictionary<string, string> OaOptionValues = new()
    {
        ["oa_binding_mode"] = "FORM_SCHEMA CUSTOM_ROUTE",
        ["oa_node_type"] = "APPROVAL CC CONDITION PARALLEL INCLUSIVE SUB_PROCESS",
        ["oa_selector_type"] = "USER MANAGER MANAGER_CHAIN FORM_USER ROLE POSITION ORG_LEADER SELF_SELECT",
        ["oa_chain_end"] = "LEVELS ROLE POSITION",
        ["oa_empty_policy"] = "MANAGER ADMIN AUTO_PASS",
        ["oa_approval_mode"] = "OR AND RATIO SEQ",
        ["oa_field_access"] = "EDIT READONLY HIDDEN",
        ["oa_self_policy"] = "AUTO_APPROVE MANAGER",
        ["oa_resubmit_mode"] = "RESTART DIRECT_BACK",
        ["oa_timeout_action"] = "REMIND ESCALATE AUTO_APPROVE AUTO_REJECT",
        ["oa_escalate_to"] = "MANAGER USER",
        ["oa_sub_mode"] = "SYNC ASYNC",
        ["oa_step_action"] = "APPROVE REJECT RETURN TRANSFER DELEGATE ADD_BEFORE ADD_AFTER REMOVE_SIGN CC CLAIM UNCLAIM",
        ["oa_condition_source"] = "FIELD DICT ORG POSITION",
        ["oa_condition_operator"] = "EQ NE GT GE LT LE",
        ["oa_intervention_action"] = "force-transfer jump terminate",
        ["oa_task_state"] = "PENDING RESERVED APPROVED REJECTED RETURNED BLOCKED AFTER REMOVED CANCELLED",
        ["oa_instance_state"] = "RUNNING RETURNED APPROVED REJECTED WITHDRAWN TERMINATED",
        ["oa_cc_unread"] = "true false"
    };

    private static readonly Dictionary<string, string> WorkspaceOptionValues = new()
    {
        ["notify_category"] = "NOTICE APPROVAL TENANT_EXPIRY SECURITY SYSTEM",
        ["notify_business_type"] = "NOTICE_APPROVAL NOTICE_PUBLISH NOTICE_RECEIPT TENANT_EXPIRY SYSTEM_ALERT OA_APPROVAL OA_CC OA_RETURN OA_FINISHED OA_REMINDER",
        ["task_schedule_mode"] = "CRON INTERVAL",
        ["task_misfire_policy"] = "DEFAULT FIRE_ONCE IGNORE SKIP",
        ["task_trigger_type"] = "SCHEDULED MANUAL MANUAL_RETRY",
        ["task_result"] = "SUCCESS FAILED SKIPPED_LOCKED",
        ["codegen_template_category"] = "CRUD TREE SUB",
        ["form_field_kind"] = "text textarea integer select user switch date",
        ["print_paper_size"] = "A3 A4 A5 LETTER",
        ["print_orientation"] = "PORTRAIT LANDSCAPE"
    };

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task BusinessOptionsAreReadOnlyLocalizedAndHaveNoImplicitSelection(int kind)
    {
        if (kind == 0) await Login();
        else await NewOwner(kind);
        var expected = new Dictionary<string, string>(AdministrationOptions)
        {
            ["file_visibility"] = "SCOPE ORG PRIVATE",
            ["notice_audience"] = "ALL ORG ROLE USER",
            ["log_source"] = "LIVE ARCHIVE ALL",
            ["log_type"] = "LOGIN OPERATION RUNTIME",
            ["log_level"] = "INFO WARN ERROR",
            ["access_realm"] = "PLATFORM TENANT",
            ["log_result"] = "true false",
            ["notice_content_format"] = "HTML PLAIN",
            ["expiry_channel"] = "IN_APP EMAIL BOTH",
            ["open_record_mode"] = "SUMMARY METADATA",
            ["oa_delivery_state"] = "PENDING SENDING DELIVERED RETRY FAILED",
            ["oa_hook_event"] = "START ARRIVE APPROVE REJECT RETURN WITHDRAW TIMEOUT APPROVED REJECTED TERMINATED",
            ["lock_state"] = "true false",
            ["report_aggregate"] = "count sum avg min max",
            ["report_sort_direction"] = "ASC DESC"
        };
        foreach (var (code, values) in OaOptionValues.Concat(WorkspaceOptionValues)) expected.Add(code, values);
        var all = (await Call("dicts/all")).AsObject();
        Assert.Equal(BuiltInDictionaryCount, all.Count);
        foreach (var language in new[] { "zh-CN", "en-US" })
        {
            Language(language);
            var catalog = (await Call("dicts/all?codes=" + string.Join("&codes=", expected.Keys))).AsObject();
            Assert.Equal(expected.Count, catalog.Count);
            AssertBusinessOptions(catalog, expected, language);
            Assert.Equal(language == "zh-CN" ? new[] { "未读", "已读" } : new[] { "Unread", "Read" },
                catalog["oa_cc_unread"]!.AsArray().Select(i => i!["label"]!.GetValue<string>()));
        }

        foreach (var code in new[] { "menu_scope", "oa_node_type", "codegen_template_category" })
        {
            var item = all[code]![0]!;
            var denied = await Call("dict-items/" + Id(item), status: 409, method: "DELETE");
            Assert.Equal(ErrorCodes.DictEnumReadOnly, denied["code"]!.ToString());
        }
    }

    private static void AssertBusinessOptions(JsonObject catalog, IEnumerable<KeyValuePair<string, string>> expected, string language)
    {
        foreach (var (code, values) in expected)
        {
            var items = catalog[code]!.AsArray();
            Assert.Equal(values.Split(' '), items.Select(item => item!["value"]!.GetValue<string>()));
            Assert.Equal(Dictionaries.Enums[code].Select(o => language == "zh-CN" ? o.Label : o.English),
                items.Select(i => i!["label"]!.GetValue<string>()));
            foreach (var item in items)
            {
                Assert.Equal("ENUM", item!["source"]!.ToString());
                Assert.False(item["isDefault"]!.GetValue<bool>());
                var label = item["label"]!.ToString();
                Assert.False(string.IsNullOrWhiteSpace(label));
                Assert.Equal(label.Trim(), label);
                Assert.NotEqual(item["value"]!.ToString(), label);
                Assert.Equal(language == "zh-CN", label.Any(c => c is >= '一' and <= '鿿'));
            }
        }
    }
}
