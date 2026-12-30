using Android.App;
using Android.App.Job;
using Chitra.Scheduling;

namespace Chitra.Phone;

/// <summary>The hourly run without a screen.</summary>
[Service(Name = "dev.kochar.chitra.ChangeJob", Permission = "android.permission.BIND_JOB_SERVICE", Exported = false)]
public class ChangeJob : JobService
{
    private CancellationTokenSource? _stop;

    public override bool OnStartJob(JobParameters? parameters)
    {
        var stop = _stop = new CancellationTokenSource();
        _ = Task.Run(async () =>
        {
            var result = await AutoChange.RunAsync(ScreenReader.Read, stop.Token);
            Android.Util.Log.Info("Chitra", $"Hourly check finished with {result}.");

            // A stopped job has already been put back by OnStopJob.
            if (!stop.IsCancellationRequested)
            {
                JobFinished(parameters, result != 0);
            }
        });
        return true;
    }

    public override bool OnStopJob(JobParameters? parameters)
    {
        _stop?.Cancel();
        return true;
    }
}
