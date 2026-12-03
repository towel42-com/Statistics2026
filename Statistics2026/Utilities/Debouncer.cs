
namespace Statistics2026.Utilities
{
    public class Debouncer
    {
        public CancellationTokenSource? CancellationToken = null;
        private readonly object _lock = new object();

        public void RunLater( int delayStart, Func<CancellationToken, Task<bool>> func, int delayBetween = 5000 )
        {
            lock( _lock )
            {
                // Cancel the previous scheduled execution
                CancellationToken?.Cancel();
                CancellationToken?.Dispose();
                CancellationToken = null;

                // Create a new token for the current execution
                CancellationToken = new CancellationTokenSource();
                CancellationToken token = CancellationToken.Token;

                // Start the delay and execution task
                _ = Task.Run( async () =>
                {
                    try
                    {
                        await Task.Delay( delayStart, token ).ConfigureAwait( false );
                        while( true )
                        {
                            bool runAgain = await func( token ).ConfigureAwait( false );
                            if( !runAgain )
                                break;
                            await Task.Delay( delayBetween, token ).ConfigureAwait( false );
                        }
                    }
                    catch( OperationCanceledException )
                    {
                        // Intentionally left blank: The task was canceled because a new call came in
                    }
                }, token );
            }
        }
    }
}
