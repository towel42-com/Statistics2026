using System;
using System.Threading;
using System.Threading.Tasks;

namespace Statistics2026.Utilities
{
    public sealed class RepairValidationIssuesTracker
    {
        public enum JobStatusState
        {
            Idle,
            Running,
            Completed,
            Failed,
            Cancelled
        }

        public class JobStatusSnapshot
        {
            public JobStatusState State { get; set; } = JobStatusState.Idle;
            public double Percent { get; set; } = 0.0;
            public string Message { get; set; } = string.Empty;
            public string? Error { get; set; } = null;
            public DateTime? StartedUtc { get; set; } = null;
            public DateTime? CompletedUtc { get; set; } = null;
        }

        private static readonly Lazy<RepairValidationIssuesTracker> _instance =
            new Lazy<RepairValidationIssuesTracker>( () => new RepairValidationIssuesTracker(), LazyThreadSafetyMode.ExecutionAndPublication );

        public static RepairValidationIssuesTracker Instance => _instance.Value;

        private readonly object _sync = new object();
        private JobStatusSnapshot _current = new JobStatusSnapshot();
        private CancellationTokenSource? _cts = null;

        private RepairValidationIssuesTracker()
        {
        }

        public JobStatusSnapshot GetSnapshot()
        {
            lock( _sync )
            {
                return new JobStatusSnapshot
                {
                    State = _current.State,
                    Percent = _current.Percent,
                    Message = _current.Message,
                    Error = _current.Error,
                    StartedUtc = _current.StartedUtc,
                    CompletedUtc = _current.CompletedUtc
                };
            }
        }

        public bool TryStart( Func<CancellationToken, Action<double, string>, Task> work )
        {
            CancellationTokenSource cts;
            lock( _sync )
            {
                if( _current.State == JobStatusState.Running )
                {
                    return false;
                }

                _cts?.Dispose();
                cts = new CancellationTokenSource();
                _cts = cts;

                _current = new JobStatusSnapshot
                {
                    State = JobStatusState.Running,
                    Percent = 0,
                    Message = "Starting...",
                    Error = null,
                    StartedUtc = DateTime.UtcNow,
                    CompletedUtc = null
                };
            }

            _ = Task.Run( async () =>
            {
                try
                {
                    await work( cts.Token, ( pct, msg ) =>
                    {
                        lock( _sync )
                        {
                            if( _current.State == JobStatusState.Running )
                            {
                                _current.Percent = Math.Max( 0, Math.Min( 100, pct ) );
                                _current.Message = msg ?? string.Empty;
                            }
                        }
                    } ).ConfigureAwait( false );

                    lock( _sync )
                    {
                        if( cts.IsCancellationRequested )
                        {
                            _current.State = JobStatusState.Cancelled;
                            _current.Message = "Cancelled";
                        }
                        else
                        {
                            _current.State = JobStatusState.Completed;
                            _current.Percent = 100;
                            _current.Message = "Completed";
                        }
                        _current.CompletedUtc = DateTime.UtcNow;
                    }
                }
                catch( OperationCanceledException )
                {
                    lock( _sync )
                    {
                        _current.State = JobStatusState.Cancelled;
                        _current.Message = "Cancelled";
                        _current.CompletedUtc = DateTime.UtcNow;
                    }
                }
                catch( Exception ex )
                {
                    lock( _sync )
                    {
                        _current.State = JobStatusState.Failed;
                        _current.Message = "Failed";
                        _current.Error = ex.Message;
                        _current.CompletedUtc = DateTime.UtcNow;
                    }
                }
                finally
                {
                    cts.Dispose();
                    lock( _sync )
                    {
                        if( ReferenceEquals( _cts, cts ) )
                        {
                            _cts = null;
                        }
                    }
                }
            }, CancellationToken.None );

            return true;
        }

        public void Cancel()
        {
            lock( _sync )
            {
                _cts?.Cancel();
            }
        }
    }
}