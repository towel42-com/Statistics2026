using MediaBrowser.Controller.Entities;
using ServiceStack;
using Statistics2026.Configuration;
using Statistics2026.Utilities;
using System.Collections.Concurrent;

namespace Statistics2026.Data
{
    public sealed partial class Statistics2026DB
    {
        private Task<Dictionary<string, (int total, Dictionary<string, int> parentToChildMapping)>> ActorCountValuesAsync( User? user, bool movies, bool playedOnly )
        {
            return GroupedMediaKeyCountValuesAsync( "ActorIds", true, user, movies, playedOnly );
        }

        public async Task<StatCard> ActorsListAsync( User? user, bool movies, bool? series )
        {
            CheckIsValid( ECheckLevel.eReport );

            Dictionary<string, (int total, Dictionary<string, int> parentToChildMapping)> actorsMap = await ActorCountValuesAsync( null, movies, false ).ConfigureAwait( false );

            string title = movies ? Constants.MovieActors : ( ( series == null || series! == true ) ? Constants.TVSeriesActors : Constants.TVEpisodeActors );
            string help = movies ? Constants.MovieActorsHelp : ( ( series == null || series! == true ) ? Constants.TVSeriesActorsHelp : Constants.TVEpisodeActorsHelp );

            var retVal = new GroupedTextBasedStatCard( title, help, EStatCardStyle.eDetailed )
            {
                SubTitle = $"Total Number of Actors: {actorsMap.Count()}",
                ListType = EListType.eNumbered
            };

            var sortedActors = actorsMap.OrderByDescending( kvp =>
                {
                    if( !movies && ( series == null || series! == true ) )
                        return kvp.Value.parentToChildMapping.Count();
                    return kvp.Value.total;
                }
            ).ToList();

            bool showImages = await Plugin.Instance!.Configuration.ShowImagesAsync( user, movies ? EReportType.eMovieReport : EReportType.eTVReport ).ConfigureAwait( false );
            int maxNumActors = await Plugin.Instance!.Configuration.NumActorsToReportAsync( user, movies ? EReportType.eMovieReport : EReportType.eTVReport ).ConfigureAwait( false );
            int numActorsAdded = 0;
            for( int ii = 0; ( ii < sortedActors.Count() ) && ( numActorsAdded < maxNumActors ); ++ii )
            {
                KeyValuePair<string, (int total, Dictionary<string, int> parentToChildMapping)> curr = sortedActors[ ii ];
                try
                {
                    BaseItem person = LibraryManager().GetItemById( new Guid( curr.Key ) );
                    if( person == null )
                        continue;

                    string text = string.Empty;
                    if( movies )
                        text = $"{person.Name}: {curr.Value.total} Movie{( ( curr.Value.total == 1 ) ? "" : "s" )}";
                    else if( series == null || series! == true )
                        text = $"{person.Name}: {curr.Value.parentToChildMapping.Count()} Series";
                    else
                        text = $"{person.Name}: {curr.Value.total} Episode{( ( curr.Value.total == 1 ) ? "" : "s" )}";

                    text = GetItemImageUrl.ItemHtmlFromItem( person, text: text, showImages );
                    retVal.AddLine( person.Name, text, false );
                    numActorsAdded++;
                }
                catch( Exception )
                {
                }
            }


            return retVal;
        }
    }
}
