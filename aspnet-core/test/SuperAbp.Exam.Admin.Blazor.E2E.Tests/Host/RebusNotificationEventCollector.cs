using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SuperAbp.Exam.Notifications;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Entities.Events.Distributed;
using Volo.Abp.EventBus.Distributed;

namespace SuperAbp.Exam.Admin.Blazor.E2E.Host;

public sealed class RebusNotificationEventCollector
{
    private readonly ConcurrentQueue<EntityCreatedEto<NotificationEto>> _events = new();
    private readonly SemaphoreSlim _signal = new(0);

    public void Record(EntityCreatedEto<NotificationEto> eventData)
    {
        _events.Enqueue(eventData);
        _signal.Release();
    }

    public async Task<EntityCreatedEto<NotificationEto>?> WaitForAsync(
        Func<EntityCreatedEto<NotificationEto>, bool> predicate,
        TimeSpan timeout)
    {
        var deadline = DateTimeOffset.UtcNow.Add(timeout);

        while (true)
        {
            var match = _events.FirstOrDefault(predicate);
            if (match != null)
            {
                return match;
            }

            var remaining = deadline - DateTimeOffset.UtcNow;
            if (remaining <= TimeSpan.Zero)
            {
                return null;
            }

            await _signal.WaitAsync(remaining);
        }
    }
}

public sealed class RebusNotificationEventCollectorHandler(RebusNotificationEventCollector collector)
    : IDistributedEventHandler<EntityCreatedEto<NotificationEto>>, ITransientDependency
{
    public Task HandleEventAsync(EntityCreatedEto<NotificationEto> eventData)
    {
        collector.Record(eventData);
        return Task.CompletedTask;
    }
}
