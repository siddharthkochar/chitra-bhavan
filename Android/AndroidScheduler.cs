using Android.App;
using Android.App.Job;
using Android.Content;
using Android.Runtime;
using Chitra.Scheduling;

namespace Chitra.Phone;

/// <summary>An hourly job that Android runs when there is a network, also after a restart of the phone.</summary>
public sealed class AndroidScheduler : IScheduler
{
    private const int JobId = 1;

    private static JobScheduler Jobs =>
        Application.Context.GetSystemService(Context.JobSchedulerService)?.JavaCast<JobScheduler>()
        ?? throw new InvalidOperationException("This phone has no job service.");

    public Task EnableAsync()
    {
        // Scheduling a job again would start its hour anew.
        if (Jobs.GetPendingJob(JobId) is not null)
        {
            return Task.CompletedTask;
        }

        var service = new ComponentName(Application.Context, Java.Lang.Class.FromType(typeof(ChangeJob)));
        var job = new JobInfo.Builder(JobId, service)
            .SetPeriodic((long)TimeSpan.FromHours(1).TotalMilliseconds)!
            .SetRequiredNetworkType(NetworkType.Any)!
            .SetPersisted(true)!
            .Build()!;
        return Jobs.Schedule(job) == JobScheduler.ResultSuccess
            ? Task.CompletedTask
            : throw new InvalidOperationException("Android did not accept the hourly job.");
    }

    public Task DisableAsync()
    {
        Jobs.Cancel(JobId);
        return Task.CompletedTask;
    }
}
