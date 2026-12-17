#if DEBUG
#define DEBUG_PLUGIN
#endif

using MediaBrowser.Model.Logging;
using System.Diagnostics;
using System.Text;

namespace Statistics2026.Utilities
{
    public class MemoryUsage
    {
        private long _managedBefore { get; set; } = 0;
        private long _managedPeak { get; set; } = 0;
        private long _managedAfter { get; set; } = 0;
        private long _processBefore { get; set; } = 0;
        private long _processAfter { get; set; } = 0;
        private bool _IsInitialized { get; set; } = false;

        public static async Task<MemoryUsage> RunAndReportMemoryAsync( Func<Task> workload )
        {
            bool debugLoggingEnabled = Plugin.Instance?._embyInterfaces.ConfigManager().CommonConfiguration?.EnableDebugLevelLogging ?? false;
#if DEBUG_PLUGIN
            debugLoggingEnabled =true;
#endif
            if( !debugLoggingEnabled )
            {
                await workload().ConfigureAwait( false );
                return new();
            }
            // Optional: Start with a clean baseline before measuring
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            var retVal = new MemoryUsage();

            // 1. Measure BEFORE
            retVal._managedBefore = GC.GetTotalMemory( forceFullCollection: false );
            retVal._processBefore = GetProcessMemory();

            // 2. Run the heavy function
            await workload().ConfigureAwait( false );

            // Measure PEAK (Optional: see how much it grew before cleanup)
            retVal._managedPeak = GC.GetTotalMemory( forceFullCollection: false );

            // 3. Force cleanup
            GC.Collect( 2, GCCollectionMode.Forced, blocking: true );
            GC.WaitForPendingFinalizers();
            GC.Collect( 2, GCCollectionMode.Forced, blocking: true );

            // 4. Measure AFTER
            retVal._managedAfter = GC.GetTotalMemory( forceFullCollection: false );
            retVal._processAfter = GetProcessMemory();
            retVal._IsInitialized = true;
            return retVal;
        }

        public void Report( ILogger logger, string prefix, LogSeverity severity = LogSeverity.Debug )
        {
            if( !_IsInitialized )
                return;

            StringBuilder builder = new();

            builder.AppendLine( $"{prefix}: --- Managed Heap Memory ---" );
            builder.AppendLine( $"{prefix}: Before: {HelperFuncs.PrettyPrintSize( _managedBefore )}" );
            builder.AppendLine( $"{prefix}: Peak:   {HelperFuncs.PrettyPrintSize( _managedPeak )}" );
            builder.AppendLine( $"{prefix}: After:  {HelperFuncs.PrettyPrintSize( _managedAfter )}" );
            builder.AppendLine( $"{prefix}: --- Total OS Process Memory (Task Manager) ---" );
            builder.AppendLine( $"{prefix}: Before: {HelperFuncs.PrettyPrintSize( _processBefore )}" );
            builder.AppendLine( $"{prefix}: After:  {HelperFuncs.PrettyPrintSize( _processAfter )}" );

            logger?.LogMultiline( "Memory Usage Report", severity, builder );
        }


        private static void ForceFullCleanup()
        {
            GC.Collect( 2, GCCollectionMode.Forced, blocking: true );
            GC.WaitForPendingFinalizers();
            GC.Collect( 2, GCCollectionMode.Forced, blocking: true );
        }

        private static long GetProcessMemory()
        {
            using var currentProcess = Process.GetCurrentProcess();
            currentProcess.Refresh();
            return currentProcess.WorkingSet64;
        }
    }
}
