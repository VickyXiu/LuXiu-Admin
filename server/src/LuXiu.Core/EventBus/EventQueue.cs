using System.Threading.Channels;
using StackExchange.Redis;

namespace LuXiu.Core;

internal record EventPointer(long TenantId, long Id);

internal interface IEventQueue
{
    void Push(EventPointer pointer);
    EventPointer? Pop();
}

internal sealed class MemoryEventQueue : IEventQueue
{
    private readonly Channel<EventPointer> queue = Channel.CreateBounded<EventPointer>(4096);
    public void Push(EventPointer pointer) => queue.Writer.TryWrite(pointer);
    public EventPointer? Pop() => queue.Reader.TryRead(out var pointer) ? pointer : null;
}

internal sealed class RedisEventQueue(IConnectionMultiplexer redis, IConfiguration cfg) : IEventQueue
{
    private readonly string key = cfg.RequiredText("Redis:Namespace") + ":events:v1";
    public void Push(EventPointer pointer) => redis.GetDatabase().ListRightPush(key, JsonSerializer.Serialize(pointer));
    public EventPointer? Pop()
    {
        var entry = redis.GetDatabase().ListLeftPop(key);
        return entry.IsNull ? null : JsonSerializer.Deserialize<EventPointer>(entry.ToString());
    }
}
