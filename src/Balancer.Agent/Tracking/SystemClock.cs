using Balancer.Core.Sessions;
using Windows.Win32;

namespace Balancer.Agent.Tracking;

internal static class SystemClock
{
    /// <summary>Reads both clocks. The second one stands still while the computer sleeps.</summary>
    public static Moment Now
    {
        get
        {
            PInvoke.QueryUnbiasedInterruptTime(out ulong awake);
            return new Moment(DateTimeOffset.Now, TimeSpan.FromTicks((long)awake));
        }
    }
}
