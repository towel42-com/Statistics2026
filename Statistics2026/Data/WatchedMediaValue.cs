using MediaBrowser.Controller.Library;

namespace Statistics2026.Utilities
{
    public class WatchedMediaValue
    {
        public WatchedMediaValue()
        {
        }

        public WatchedMediaValue( string itemId )
        {
            ItemId = itemId;
            if( string.IsNullOrWhiteSpace( itemId ) )
            {
                throw new Exception( "invalid itemId" );
            }
        }

        public string ItemId { get; private set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public long TotalTickCount { get; set; } = 0;

        public long KeyValue => MinutesPerUser;
        private long SecondsPerUser => (long)Math.Round( TickCountPerUser / 10_000_000 );
        private long MinutesPerUser => (long)Math.Round( (TickCountPerUser / 10_000_000) / 60 );

        public string Title()
        {
            if( NumUsers == 1 )
            {
                return $"{Name} - Watched for {TimePerUser()}";
            }
            else
            {
                return $"{Name} - Watched an average of {TimePerUser()} per user";
            }
        }
        private string TimePerUser()
        {
            const long minutesPerHour = 60;
            const long minutesPerDay = 24 * minutesPerHour;     // 1,440
            const long minutesPerYear = 365 * minutesPerDay;   // 525,600

            long years = MinutesPerUser / minutesPerYear;
            long rem = MinutesPerUser % minutesPerYear;

            long days = rem / minutesPerDay;
            rem %= minutesPerDay;

            long hours = rem / minutesPerHour;
            long minutes = rem % minutesPerHour;

            string y = years == 1 ? "year" : "years";
            string d = days == 1 ? "day" : "days";
            string h = hours == 1 ? "hour" : "hours";
            string m = minutes == 1 ? "minute" : "minutes";

            List<string> components = [];
            if( years > 0 )
                components.Add( $"{years} {y}" );
            if( days > 0 )
                components.Add( $"{days} {d}" );
            if ( hours > 0 )
                components.Add( $"{hours} {h}" );
            components.Add( $"{minutes} {m}" );

            string retVal = string.Join( ", ", components );
            return retVal;
        }

        public double TickCountPerUser { get; private set; } = 0.0;
        private int NumUsers { get; set; } = 0;
        public string ImageUrl { get; private set; } = string.Empty;


        public void SetupImage( ILibraryManager libManager )
        {
            ImageUrl = GetItemImageUrl.ItemImageUrlFromItemId( ItemId, libManager );
        }

        public void SetNumberOfUsers( int numUsers )
        {
            NumUsers = numUsers;
            TickCountPerUser = numUsers == 0 ? 0.0 : ( 1.0 * TotalTickCount ) / ( 1.0 * numUsers );
        }

        public static WatchedMediaValue operator +( in WatchedMediaValue lhs, in WatchedMediaValue rhs )
        {
            if( lhs.ItemId != rhs.ItemId
                || lhs.Name != rhs.Name
                || lhs.ImageUrl != rhs.ImageUrl
                )
            {
                throw new Exception( "Left and Right are not for the same media item" );
            }

            var retVal = new WatchedMediaValue()
            {
                ItemId = lhs.ItemId,
                Name = lhs.Name,
                ImageUrl = lhs.ImageUrl,
                TotalTickCount = lhs.TotalTickCount + rhs.TotalTickCount,
            };

            if( retVal.NumUsers > 0 )
            {
                retVal.SetNumberOfUsers( lhs.NumUsers + rhs.NumUsers );
            }
            return retVal;
        }
    }
}
