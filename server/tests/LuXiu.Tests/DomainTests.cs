using LuXiu.Application;
using LuXiu.Core;
using Xunit;

public class DomainTests
{
    [Fact]
    public void RevisionInvalidatesApprovalAndOldCommands()
    {
        var n = new Notice { PublishMode = "APPROVAL", Status = "DRAFT", ContentVersion = 1 };
        NoticeFlow.Transition(n, "approve", new User { Id = 42 }, DateTime.UtcNow);
        Assert.Equal(42L, n.ApprovedBy);
        NoticeFlow.Revise(n);
        Assert.Null(n.ApprovedBy);
        Assert.Equal("DRAFT", n.Status);
        Assert.Equal(ErrorCodes.NoticeContentConflict,
            Assert.Throws<Fault>(() => NoticeFlow.Ensure(n, 0, 1, true)).Code);
        Assert.Throws<Fault>(() => NoticeFlow.Publish(n, 2, DateTime.UtcNow));
    }

    [Fact]
    public void ScheduledPublicationAndReceiptDenominator()
    {
        var now = DateTime.UtcNow;
        var n = new Notice { Status = "DRAFT", PublishMode = "DIRECT", ReceiptMode = "MANUAL", AudienceType = "USER" };
        NoticeFlow.Transition(n, "schedule", new User(), now, now.AddMinutes(1));
        Assert.False(NoticeFlow.CanDispatch(n, true, now.AddMinutes(7)));
        NoticeFlow.Reconfirm(n);
        var audience = AudienceRules.Normalize(["2", "1", "2"]);
        NoticeFlow.Publish(n, audience.Length, now);
        Assert.Equal(2, n.ExpectedReceiptCount);
        NoticeFlow.Transition(n, "withdraw", new User(), now);
        Assert.Equal("WITHDRAWN", n.Status);
        Assert.False(DeliveryRules.CanMove("CLOSED", "READ"));
        Assert.True(DeliveryRules.CanMove("READ", "CLOSED"));
        Assert.False(DeliveryRules.Safe("//example.org"));
    }

    [Theory]
    [InlineData(DateTimeKind.Utc)]
    [InlineData(DateTimeKind.Unspecified)]
    public void ShanghaiTimeTreatsDatabaseTimestampsAsUtc(DateTimeKind kind)
    {
        var time = new DateTime(2026, 12, 31, 16, 0, 1, kind);
        Assert.Equal(new DateTime(2027, 1, 1, 0, 0, 1), ExpiryCalendar.ToShanghaiTime(time));
    }

    [Theory]
    [InlineData(false, "自动去重跳过", "自动同意")]
    [InlineData(true, "Auto-skipped (duplicate)", "Automatically approved")]
    public void OaPrintDistinguishesSkippedAndApprovedActions(bool english, string skipped, string approved)
    {
        Assert.Equal(skipped, OaOutputService.Action("AUTO_SKIP", english));
        Assert.Equal(approved, OaOutputService.Action("AUTO_APPROVE", english));
    }

    [Fact]
    public void ShanghaiDayAndProtectedSystem()
    {
        var day = new ExpiryCalendar(DateTimeOffset.Parse("2026-06-01T16:01:00Z"));
        var (start, end) = day.Bounds("EXPIRING_7D");
        Assert.Equal(7, day.Remaining(end.AddTicks(-1)));
        Assert.Equal(-1, day.Remaining(start.AddTicks(-1)));
        Assert.Throws<Fault>(() => TenantRules.Protect(Store.System));
        var tenant = new Tenant { TenantType = 2, DbType = 2, ConfigId = "acme" };
        TenantRules.ValidateConnection(tenant, "acme.db");
        Assert.Throws<Fault>(() => TenantRules.ValidateConnection(tenant, "../other.db"));
        Assert.Throws<Fault>(() => TenantRules.HasReplicas("[null]"));
    }

    [Theory]
    [InlineData(true, "TENANT", ErrorCodes.DictOwnerInvalid)]
    [InlineData(false, "SYSTEM", ErrorCodes.DictSystemForbidden)]
    [InlineData(true, "system", ErrorCodes.DictOwnerInvalid)]
    [InlineData(false, " TENANT ", ErrorCodes.DictOwnerInvalid)]
    public void DictionaryOwnershipMustMatchCurrentScope(bool system, string submitted, string error)
    {
        var type = new DictType { TenantId = system ? Store.System : 42, IsTenant = "Y" };
        DictionaryRules.Writable(type, type.OwnerScope, system, true);
        Assert.Equal(error, Assert.Throws<Fault>(() => DictionaryRules.Writable(type, submitted, system, true)).Code);
    }

    [Fact]
    public void DictionariesAndTranslationKeysHaveExplicitOwners()
    {
        Assert.Throws<Fault>(() => DictionaryRules.Writable(new DictType { IsTenant = "Y" }, "SYSTEM", false, true));
        TranslationKeys.Check("SysMenu", 1, "title", "zh-CN");
        TranslationKeys.Check("Product", 1, "name", "en-US");
        Assert.Throws<Fault>(() => TranslationKeys.Check("SysUnknown", 1, "label", "en-US"));
        Assert.Throws<Fault>(() => TranslationKeys.Check("SysMenu", 1, "Title", "zh-CN"));
    }

    [Fact]
    public void MenusMustBeGrantableAndParentsAcyclic()
    {
        Assert.Throws<Fault>(() => OrganizationRules.CheckParent(1, 2, new Dictionary<long,long> { [2] = 1 }));
        var menu = new Menu { Id = 5, SuperAdminOnly = true };
        Assert.Throws<Fault>(() => OrganizationRules.CheckGrant([5], 1, [], [menu], false, true, new HashSet<long>(), null));
        Assert.Throws<Fault>(() => OrganizationRules.CheckGrant([], 5, [8], [], false, false, new HashSet<long>(), new HashSet<long> { 7 }));
    }
}
