#if DEBUG
//#define DEBUG_PLUGIN_IMAGES
//#define DEBUG_PLUGIN_ASYNC
//#define DEBUG_DB
#endif
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Logging;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Querying;
using MediaBrowser.Model.Services;
using ServiceStack;
using Statistics2026.Data;
using Statistics2026.Features;
using System.Text;
using static Statistics2026.Data.Statistics2026DB;

namespace Statistics2026.Utilities
{
    public static class EmbyHelperFuncs
    {
        public static async Task MoveMediaLocationsAsync( EmbyInterfaces embyInterfaces )
        {
#if DEBUG_PLUGIN_IMAGES
            bool copyImages( BaseItem item )
            {
                if( item == null )
                    return false;

                if( item is Video videoItem )
                {
                    if( ( videoItem is Movie )
                        || ( videoItem is Episode )
                        || ( videoItem is MusicVideo ) )
                        return true;
                    return false;
                }

                if( item is Audio )
                    return true;

                if( item is Folder )
                    return true;

                //embyInterfaces.Logger().Debug( $"Item: {item.Name} - {item.MediaType} - {item.GetType()}" );

                var allParents = item.GetParents().ToList();
                foreach( var parent in allParents )
                {
                    var parentType = parent.MediaType;
                    //embyInterfaces.Logger().Debug( $"CollectionFolder parent: {parent.Name} - {parentType} - {parent.GetType()}" );
                    if( parent is PhotoAlbum photoAlbum )
                    {
                        return false;
                    }
                    else if( parent is Folder folder )
                    {
                        if( parent.Parent is AggregateFolder )
                        {
                            // top level folder
                            if( parent.Name == "photos" )
                            {
                                return false;
                            }
                            break;
                        }
                    }
                }
                return true;
            }

            var query = new InternalItemsQuery
            {
                IsVirtualItem = false,
                Recursive = true
            };

            embyInterfaces.Logger().Debug( $"Updating Library paths: From '{DBLocation.getOldLocations().Join( ", " )}' to '{DBLocation.getNewLocation()}'" );

            BaseItem[] allItems = embyInterfaces.LibraryManager().GetItemList( query );

            var items = allItems.Where( item =>
                   DBLocation.isOldLocation( item.Path )
                || ( item.ImageInfos != null && item.ImageInfos.Any( imageInfo => DBLocation.isOldLocation( imageInfo.Path ) ) )
            ).ToList();

            ConcurrentBag<BaseItem> modifiedItems = [];
            long numItemsModified = 0;
            long numImagesModified = 0;
            long count = -1;

            var pool = items.Select( ( item, index ) => Task.Run( () =>
            {
                if( item == null )
                    return;

                bool copyFile = copyImages( item );

                var isModified = false;
                var numCurrImageModified = 0;
                if( DBLocation.isOldLocation( item.Path ) )
                {
                    numCurrImageModified++;
                    item.Path = DBLocation.updateLocation( item.Path, false, embyInterfaces.Logger() ).path;
                    isModified = true;
                }
                var allImageInfos = item.ImageInfos;
                for( int jj = 0; jj < allImageInfos.Count(); ++jj )
                {
                    var imageInfo = allImageInfos[ jj ];
                    if( imageInfo == null )
                        continue;

                    if( DBLocation.isOldLocation( imageInfo.Path ) )
                    {
                        bool aOK = false;
                        (imageInfo.Path, aOK) = DBLocation.updateLocation( imageInfo.Path, copyFile, embyInterfaces.Logger() );
                        if( aOK )
                        {
                            numCurrImageModified++;
                            item.SetImage( imageInfo, 0 );
                            allImageInfos[ jj ] = imageInfo;
                        }
                    }
                }

                var imagesModified = Interlocked.Read( ref numImagesModified );
                if( numCurrImageModified != 0 )
                {
                    imagesModified = Interlocked.Add( ref numImagesModified, numCurrImageModified );
                    item.ImageInfos = allImageInfos;
                    isModified = true;
                }

                var numModified = Interlocked.Read( ref numItemsModified );
                if( isModified )
                {
                    numModified = Interlocked.Increment( ref numItemsModified );
                    modifiedItems.Add( item );
                }

                var ii = Interlocked.Increment( ref count );
                if( ( ii % 1000 ) == 0 )
                {
                    embyInterfaces.Logger().Debug( $"Updating Library paths ({ii} of {items.Count()} - {numModified} items, {imagesModified} images modified)" );
                }
            } ) );

            await Task.WhenAll( pool );
            embyInterfaces.Logger().Debug( $"Updating Library paths - {numItemsModified} items, {numImagesModified} images modified)" );
            count = 0;
            foreach( var item in modifiedItems )
            {
                if( ( ( count++ ) % 1000 ) == 0 )
                {
                    embyInterfaces.Logger().Debug( $"Updating Library Items - ({count} of {modifiedItems.Count}" );
                }
                embyInterfaces.LibraryManager().UpdateItem(
                    item,
                    item.GetParent(),
                    ItemUpdateType.None,
                    null
                );
            }
#endif
        }

        public static List<T> GetLibraryItems<T>( User? user, ILibraryManager libManager, bool getImages = true )
        {
            if( libManager == null )
                return [];

            var query = new InternalItemsQuery( user )
            {
                IncludeItemTypes = new[] { typeof( T ).Name },
                Recursive = true,
                IsVirtualItem = false
            };
            if( getImages )
            {
                query.DtoOptions = new DtoOptions( true )
                {
                    ImageTypes = new[] { ImageType.Thumb, ImageType.Thumbnail },
                    EnableImages = true
                };
            }

            return libManager.GetItemList( query ).OfType<T>().ToList();
        }

        public static List<Video> GetAllMovies( User? user, ILibraryManager libManager )
        {
            if( libManager == null )
                return [];

            var query = new InternalItemsQuery( user )
            {
                IncludeItemTypes = new[] { typeof( Movie ).Name },
                Recursive = true,
                IsVirtualItem = false
            };
            query.DtoOptions = new DtoOptions( true )
            {
                ImageTypes = new[] { ImageType.Thumb, ImageType.Thumbnail },
                EnableImages = true
            };

            return libManager.GetItemList( query ).OfType<Video>().ToList();
        }

        public static List<Video> GetAllEpisodesAndMovies( User? user, ILibraryManager libManager )
        {
            if( libManager == null )
                return [];

            var query = new InternalItemsQuery( user )
            {
                IncludeItemTypes = new[] { typeof( Movie ).Name, typeof( Episode ).Name },
                Recursive = true,
                IsVirtualItem = false
            };
            query.DtoOptions = new DtoOptions( true )
            {
                ImageTypes = new[] { ImageType.Thumb, ImageType.Thumbnail },
                EnableImages = true
            };

            return libManager.GetItemList( query ).OfType<Video>().ToList();
        }

        public static (List<Video>? forUser, List<Video>? forAll) GetAllEpisodesAndMovies( User? user, ILibraryManager libManager, bool computeForNonUsers )
        {
            if( libManager == null )
                return (null, null);

            List<Video>? forUser = ( user != null ) ? GetAllEpisodesAndMovies( user, libManager ) : null;
            List<Video>? all = computeForNonUsers ? GetAllEpisodesAndMovies( null, libManager ) : null;

            return (forUser, all);
        }

        public static List<BoxSet> GetAllBoxSets( User? user, ILibraryManager libManager )
        {
            List<BoxSet> boxSets = GetLibraryItems<BoxSet>( user, libManager );
            return boxSets;
        }

        public static IEnumerable<Movie> GetMoviesInCollection( BoxSet collection, ILibraryManager libManager )
        {
            var query = new InternalItemsQuery
            {
                CollectionIds = new[] { collection.InternalId },
                Recursive = true,
                IncludeItemTypes = new[] { nameof( Movie ) },
                GroupByPresentationUniqueKey = true
            };
            BaseItem[] baseItems = libManager.GetItemList( query );

            IEnumerable<Movie> videos = baseItems.OfType<Movie>();
            return videos;
        }

        public static List<Episode> GetAllEpisodesForSeries( User? user, ILibraryManager libManager, Series series )
        {
            var query = new InternalItemsQuery( user )
            {
                IncludeItemTypes = new[] { typeof( Episode ).Name },
                Recursive = true,
                IsVirtualItem = false,
                Parent = series
            };

            var episodes = libManager.GetItemList( query ).OfType<Episode>().ToList();
            return episodes;
        }

        public static Person[] GetActorsForVideo( Video video, ILibraryManager libraryManager )
        {
            var results = new List<Person>();

            List<PersonInfo> peopleInfo = libraryManager.GetItemPeople( new InternalPeopleQuery
            {
                ItemIds = new[] { video.InternalId },
                PersonTypes = new[] { PersonType.Actor },
                EnableIds = true
            } );

            // 2. Fetch each full Person BaseItem and add it to the list
            foreach( PersonInfo? info in peopleInfo )
            {
                if( libraryManager.GetItemById( info.Id ) is Person personEntity )
                {
                    results.Add( personEntity );
                }
            }

            // 3. Return as a Person[] array
            return results.ToArray();
        }


        public static List<Series> GetAllSeries( User? user, ILibraryManager libManager, bool includeEmptySeries )
        {
            List<Series> series = GetLibraryItems<Series>( user, libManager );
            if( includeEmptySeries )
                return series;

            series = series.Where( series =>
            {
                List<Episode> episodes = GetAllEpisodesForSeries( user, libManager, series );
                return ( episodes.Count() != 0 );
            } ).ToList();

            if( series == null )
                return [];

            return series;
        }

        public static Season? GetSeasonFromSeries( Series series, int seasonNum )
        {
            QueryResult<BaseItem> result = series.GetItems( new InternalItemsQuery
            {
                IncludeItemTypes = new[] { nameof( Season ) },
                Recursive = true
            } );

            var seasons = result.Items.OfType<Season>().ToList();
            foreach( Season? season in seasons )
            {
                if( season.IndexNumber == seasonNum )
                    return season;
            }

            return null;
        }

        public static List<string> GetAllIds( IEnumerable<BaseItem> items )
        {
            HashSet<string> ids = [];
            foreach( BaseItem item in items )
            {
                ids.Add( item.Id.ToString() );
            }
            return ids.ToList();
        }

        public static Movie? GetMovieByTmdbId( ILibraryManager libraryManager, string tmdbId )
        {
            var query = new InternalItemsQuery
            {
                // Target only Movie types to ensure accuracy
                IncludeItemTypes = new[] { typeof( Movie ).Name },
                // Look up by the formatted provider string
                AnyProviderIdEquals = new[]
                {
                    new KeyValuePair<string, string>("Tmdb", tmdbId)
                },
                // Search across all libraries recursively
                Recursive = true
            };

            // Execute query and grab the first match
            BaseItem[] result = libraryManager.GetItemList( query );
            if( result == null )
                return null;

            return result.FirstOrDefault() as Movie;
        }

        public static Episode? GetEpisodeFromTmdbId( ILibraryManager libraryManager, Season embySeason, string tmdbId, int episodeNum )
        {
            if( embySeason == null )
                return null;

            var query = new InternalItemsQuery
            {
                Parent = embySeason,
                // Target only Movie types to ensure accuracy
                IncludeItemTypes = new[] { typeof( Episode ).Name },
                // Look up by the formatted provider string
                AnyProviderIdEquals = new[]
                {
                    new KeyValuePair<string, string>("Tmdb", tmdbId)
                },
                // Search across all libraries recursively
                Recursive = true
            };

            // Execute query and grab the first match
            BaseItem[] result = libraryManager.GetItemList( query );
            if( result != null && result.Count() != 0 )
            {
                var episode = result.FirstOrDefault() as Episode;
                if( episode != null )
                    return episode;
            }

            QueryResult<BaseItem> queryResult = embySeason.GetItems( new InternalItemsQuery
            {
                IncludeItemTypes = new[] { nameof( Episode ) },
                Recursive = true
            } );

            // Extract the episode numbers
            Episode retVal = queryResult.Items
                .OfType<Episode>()
                .FirstOrDefault( ep =>
                ep.IndexNumber == episodeNum ||
                ( ep.IndexNumberEnd != null && ( ep.IndexNumber <= episodeNum ) && ( ep.IndexNumberEnd >= episodeNum ) ) )
                ;

            return retVal;
        }

        public static BaseItem? GetLastMovieOrEpisodeAdded( EmbyInterfaces? embyInterfaces, EWhichMediaList whichMedia = EWhichMediaList.eMovies | EWhichMediaList.eEpisodes )
        {
            if( embyInterfaces == null )
                return null;

            List<string> itemTypes = [];
            if( ( ( whichMedia & EWhichMediaList.eMovies ) != 0 ) )
            {
                itemTypes.Add( "Movie" );
            }
            if( ( ( whichMedia & EWhichMediaList.eEpisodes ) != 0 ) )
            {
                itemTypes.Add( "Episode" );
            }

            int limit = 10;
            while( true )
            {
                var query = new InternalItemsQuery
                {
                    IsFolder = false,
                    OrderBy = new[] { new ValueTuple<string, SortOrder>( ItemSortBy.DateCreated, SortOrder.Descending ) },
                    IsVirtualItem = false,
                    IncludeItemTypes = itemTypes.ToArray(),
                    Recursive = true,
                    Limit = limit
                };

                BaseItem[] items = embyInterfaces.LibraryManager().GetItemList( query );
                foreach( BaseItem? item in items )
                {
                    if( item.DateCreated == DateTimeOffset.MinValue )
                        continue;
                    return item;
                }
                // no valid dates found double the limit;
                if( items.Count() < limit )
                    break;
                limit *= 2;
            }
            return null;
        }

        public static Video? GetLastMovieAdded( EmbyInterfaces? embyInterfaces )
        {
            return (Video?)GetLastMovieOrEpisodeAdded( embyInterfaces, EWhichMediaList.eMovies );
        }

        public static Video? GetLastEpisodeAdded( EmbyInterfaces? embyInterfaces )
        {
            return (Video?)GetLastMovieOrEpisodeAdded( embyInterfaces, EWhichMediaList.eEpisodes );
        }

        public static User? GetLastAddedUser( EmbyInterfaces? embyInterfaces )
        {
            if( embyInterfaces == null )
                return null;

            List<User> queryResult = EmbyHelperFuncs.GetAllUsers( embyInterfaces, false );
            if( queryResult != null )
            {
                // 3. Find the newest user by sorting their creation date
                IOrderedEnumerable<User> users = queryResult
                    .OrderByDescending( u => u.DateCreated );

                foreach( User? user in users )
                {
                    if( user == null )
                        continue;

                    if( user.DateCreated == DateTimeOffset.MinValue )
                        continue;

                    return user;
                }
            }
            return null;
        }


        public static async Task UpdateLastAddedAsync( EmbyInterfaces? embyInterfaces, List<string> reason, Statistics2026DB db )
        {
            BaseItem? lastMediaAdded = EmbyHelperFuncs.GetLastMovieOrEpisodeAdded( embyInterfaces );
            DateTimeOffset? lastAdded = null;
            if( lastMediaAdded != null && lastMediaAdded!.DateCreated != DateTimeOffset.MinValue )
            {
                lastAdded = lastMediaAdded!.DateCreated;
            }
            User? lastUserAdded = EmbyHelperFuncs.GetLastAddedUser( embyInterfaces );
            if( lastUserAdded != null && lastUserAdded!.DateCreated != DateTimeOffset.MinValue )
            {
                if( lastAdded == null )
                    lastAdded = lastUserAdded!.DateCreated;
                else if( lastAdded < lastUserAdded!.DateCreated )
                    lastAdded = lastUserAdded!.DateCreated;
            }
            if( lastAdded != null && lastAdded != DateTimeOffset.MinValue )
            {
                await db.SetLastUpdatedAsync( Statistics2026DB.EAction.LastMediaOrUserAdded, reason, 0, lastAdded.Value ).ConfigureAwait( false );
            }
        }

        public static BaseItem? getLatestItem( BaseItem? lhs, BaseItem? rhs )
        {
            if( rhs == null || ( rhs.DateCreated == null ) )
            {
                return lhs;
            }
            if( lhs == null || ( lhs.DateCreated == null ) )
            {
                return rhs;
            }

            if( lhs.DateCreated! >= rhs.DateCreated! )
                return lhs;
            return rhs;
        }

        public static (BaseItem? item, string reason) getLastItemOfConsequenceAdded( EmbyInterfaces? embyInterfaces )
        {
            BaseItem? latestItem = null;

            // all items analyzed are tied to new episodes, movies or users

            Video? lastMovieAddedToServer = EmbyHelperFuncs.GetLastMovieAdded( embyInterfaces );
            if( lastMovieAddedToServer != null && lastMovieAddedToServer!.DateCreated != DateTimeOffset.MinValue )
            {
                embyInterfaces?.Logger().Info( $"Last Movie added: '{MediaInfo.GetDisplayName( lastMovieAddedToServer )}' on '{lastMovieAddedToServer!.DateCreated.LocalDateTime}'" );
                latestItem = getLatestItem( latestItem, lastMovieAddedToServer );
            }

            Video? lastEpisodeAddedToServer = EmbyHelperFuncs.GetLastEpisodeAdded( embyInterfaces );
            if( lastEpisodeAddedToServer != null && lastEpisodeAddedToServer!.DateCreated != DateTimeOffset.MinValue )
            {
                embyInterfaces?.Logger().Info( $"Last Episode added: '{MediaInfo.GetDisplayName( lastEpisodeAddedToServer )}' on '{lastEpisodeAddedToServer!.DateCreated.LocalDateTime}'" );
                latestItem = getLatestItem( latestItem, lastEpisodeAddedToServer );
            }

            User? lastUserAddedToServer = EmbyHelperFuncs.GetLastAddedUser( embyInterfaces );
            if( lastUserAddedToServer != null && lastUserAddedToServer!.DateCreated != DateTimeOffset.MinValue )
            {
                embyInterfaces?.Logger().Info( $"Last User added: '{lastUserAddedToServer.Name}' on '{lastUserAddedToServer!.DateCreated.LocalDateTime}'" );
                latestItem = getLatestItem( latestItem, lastUserAddedToServer );
            }

            if( latestItem == null )
            {
                return (null, "<No Item Found>");
            }

            string name = string.Empty;
            DateTimeOffset? dateCreated = latestItem?.DateCreated;
            if( latestItem is Video )
            {

                name = MediaInfo.GetDisplayName( latestItem as Video );
                if( name.IsNullOrEmpty() )
                    name = latestItem!.Name;
            }
            else
                name = latestItem!.Name;

            string msg = $"Last Item Added: {latestItem.GetType().Name} - '{name}'";
            if( dateCreated != null )
                msg += $" on '{dateCreated?.LocalDateTime}'";
            embyInterfaces?.Logger().Info( msg );

            return (latestItem, msg);
        }

        public static async Task<(bool runFullAnalysis, bool runMissingAnalysis, List<string> reasons)> AnalysisOutOfDateAsync( EmbyInterfaces? embyInterfaces, List<string> reasons, Statistics2026DB db )
        {
            if( embyInterfaces == null || Plugin.Instance == null )
                return (false, false, reasons);

            if( Plugin.Instance.Configuration.systemSettings.disableOODChecks == true )
            {
                embyInterfaces.Logger().Info( "Skipping Out of Date Analysis due to options settings." );
                return (false, false, reasons);
            }

            ILogger? logger = embyInterfaces.LogManager().GetLogger( "Statistics2026 - OOD Analysis" ) ?? null;
            embyInterfaces._logger = logger;

            logger?.Info( $"Starting OOD Analysis - Reasons: {string.Join( ", ", reasons )}" );

            bool runFullAnalysis = false;

            EDBState dbState = Plugin.Instance!.CurrDBState();
            if( dbState != EDBState.eFullyInitialized )
            {
                string msg = "Database needs initialization";
                logger?.Info( msg );
                reasons.Add( msg );
                runFullAnalysis = true;
            }

            DateTimeOffset? lastAnalysisAdded = ( await db.GetLastUpdatedAsync( EAction.LastMediaOrUserAdded ).ConfigureAwait( false ) ).when;
            if( !runFullAnalysis )
            {
                if( ( ( lastAnalysisAdded == null ) || ( lastAnalysisAdded.Value == DateTimeOffset.MinValue ) ) )
                {
                    string msg = "Analysis has not been run yet";
                    logger?.Info( msg );
                    reasons.Add( msg );
                    runFullAnalysis = true;
                }
                else
                {
                    logger?.Info( $"Last Analysis run: {lastAnalysisAdded.Value.LocalDateTime}" );
                }
            }

            if( !runFullAnalysis )
            {
                (int curr, int inDB) = await db.TotalMediaCountAsync().ConfigureAwait( false );
                if( curr != inDB )
                {
                    string msg = $"Media count has changed since last run, re-running Complete Statistical Analysis";
                    logger?.Info( msg );
                    reasons.Add( msg );
                    runFullAnalysis = true;
                }
            }

            bool runMissingAnalysis = false;
            if( !runFullAnalysis )
            {
                (BaseItem? latestItem, string? reason) = getLastItemOfConsequenceAdded( embyInterfaces );
                if( latestItem != null && latestItem.DateCreated != DateTimeOffset.MinValue )
                {
                    if( lastAnalysisAdded < latestItem.DateCreated )
                    {
                        string msg = $"Last analysis was run before the latest item was added, running Missing Analysis";
                        logger?.Info( msg );
                        reasons.Add( reason );
                        reasons.Add( msg );
                        runMissingAnalysis = true;
                    }
                }
            }

            if( runFullAnalysis )
            {
                return (runFullAnalysis, runFullAnalysis, reasons);
            }

            DateTimeOffset? lastMissingAnalysis = null;
            DateTimeOffset? lastMissingEpisodeAnalysis = ( await db.GetLastUpdatedAsync( EAction.MissingEpisodesAnalysis ).ConfigureAwait( false ) ).when;
            if( lastMissingEpisodeAnalysis == null || lastMissingEpisodeAnalysis.Value == DateTimeOffset.MinValue )
            {
                runMissingAnalysis = true;
                string msg = "Missing Episode Analysis has not been run yet";
                logger?.Info( msg );
                reasons.Add( msg );
            }
            else
            {
                lastMissingAnalysis = lastMissingEpisodeAnalysis;
                logger?.Info( $"Last Missing Episode Analysis run: {lastMissingEpisodeAnalysis.Value.LocalDateTime}" );
            }

            DateTimeOffset? lastMissingMovieAnalysis = ( await db.GetLastUpdatedAsync( EAction.MissingMoviesAnalysis ).ConfigureAwait( false ) ).when;
            if( lastMissingMovieAnalysis == null || lastMissingMovieAnalysis.Value == DateTimeOffset.MinValue )
            {
                runMissingAnalysis = true;
                string msg = "Missing Movie Analysis has not been run yet";
                logger?.Info( msg );
                reasons.Add( msg );
            }
            else
            {
                logger?.Info( $"Last Missing Movie Analysis run: {lastMissingMovieAnalysis.Value.LocalDateTime}" );
                if( lastMissingAnalysis == null )
                    lastMissingAnalysis = lastMissingMovieAnalysis;
                else if( lastMissingMovieAnalysis > lastMissingAnalysis.Value )
                {
                    lastMissingAnalysis = lastMissingMovieAnalysis;
                }
            }

            if( !runMissingAnalysis )
            {
                string msg = string.Empty;
                if( lastMissingAnalysis == null || lastMissingAnalysis == DateTimeOffset.MinValue )
                {
                    msg = "Missing Analysis has not been run, running missing analysis.";
                }
                else if( lastMissingAnalysis.Value.UtcDateTime.Date != DateTimeOffset.UtcNow.Date )
                {
                    msg = "Missing Analysis has not been run today, running missing analysis.";
                }
                else
                {
                    logger?.Info( "Missing Analysis has already been run since new items added, not running missing analysis." );
                }
                if( !msg.IsEmpty() )
                {
                    logger?.Info( msg );
                    reasons.Add( msg );
                    runMissingAnalysis = true;
                }
            }

            logger?.Info( $" OOD Analysis Results -: Run Full Analysis: {runFullAnalysis} Run Missing Analysis: {runMissingAnalysis}" );

            return (runFullAnalysis, runMissingAnalysis, reasons);
        }

        public static List<User> GetAllUsers( EmbyInterfaces? embyInterfaces, bool limitToRemoteAccess = true )
        {
            if( embyInterfaces == null )
                return [];

            var userQuery = new UserQuery();
            if( limitToRemoteAccess )
            {
                userQuery.EnableRemoteAccess = true;
            }

            List<User> retVal = embyInterfaces.UserManager().GetUserList( userQuery ).ToList();
#if DEBUG_DB
            var limitUsersTo = DBDebug.getLimitUsersToList();
            retVal = retVal.Where( u => limitUsersTo.Contains( u.Name ) ).ToList();
#endif
            return retVal;
        }

        public static User? GetUserByName( string userName, EmbyInterfaces embyInterfaces )
        {
            if( embyInterfaces == null )
                throw new ArgumentNullException( "_embyInterfaces is null." );

            return embyInterfaces.GetUserByName( userName );
        }

        public static User? GetUserById( Guid id, EmbyInterfaces embyInterfaces )
        {
            if( embyInterfaces == null )
                throw new ArgumentNullException( "_embyInterfaces is null." );

            User? user = embyInterfaces.GetUserById( id );
            return user;
        }

        public static Genre? GetGenreByName( string genreName, EmbyInterfaces embyInterfaces )
        {
            if( string.IsNullOrWhiteSpace( genreName ) )
            {
                return null;
            }

            var query = new InternalItemsQuery
            {
                IncludeItemTypes = new[] { nameof( Genre ) },
                Name = genreName,
                Recursive = true
            };

            BaseItem[] results = embyInterfaces.LibraryManager().GetItemList( query );

            return results
                .OfType<Genre>()
                .FirstOrDefault( genre => string.Equals( genre.Name, genreName, StringComparison.OrdinalIgnoreCase ) );
        }

        public static string GetExpectedNameForResourcePath( string path, string ns )
        {
            int pos = path.LastIndexOf( '.' );
            string baseName = path;
            string ext = string.Empty;

            while( baseName.StartsWith( ns + "_" ) )
            {
                baseName = baseName.Substring( ns.Length + 1 );
            }

            if( pos != -1 )
            {
                ext = path.Substring( pos ).ToLower();
                if( ( ext == ".css" ) || ( ext == ".js" ) || ( ext == ".html" ) )
                {
                    baseName = path.Substring( 0, pos );
                }
                if( ext == ".html" )
                {
                    ext = "";
                }
            }
            string retVal = baseName.Replace( ".", "_" ) + ext;
            if( !retVal.StartsWith( ns + "_" ) )
                retVal = $"{ns}_{retVal}";
            return retVal;
        }

        public static void validatePluginResourcePages( IEnumerable<PluginPageInfo> pages, object plugin, string ns, EmbyInterfaces embyInterfaces, bool forceShowKnownResources = false )
        {
            List<(string currName, string correctName)> misnamedPages = [];
            foreach( PluginPageInfo page in pages )
            {
                string nameForPath = GetExpectedNameForResourcePath( page.EmbeddedResourcePath, ns );

                if( !page.Name.StartsWith( ns ) )
                {
                    misnamedPages.Add( (page.Name, nameForPath) );
                }
                else if( page.Name != nameForPath )
                {
                    misnamedPages.Add( (page.Name, nameForPath) );
                }
            }

            List<string> pageMissingInResources = [];
            foreach( PluginPageInfo page in pages )
            {
                string path = page.EmbeddedResourcePath;
                if( plugin.GetType().Assembly.GetManifestResourceInfo( path ) == null )
                {
                    pageMissingInResources.Add( path );
                }
            }

            string[] resourcePaths = plugin.GetType().Assembly.GetManifestResourceNames();
            List<string> resourceMissingInPages = [];
            foreach( string? resourcePath in resourcePaths )
            {
                bool found = false;

                string ext = ( new FileInfo( resourcePath ) ).Extension;
                if( ( ext != ".js" ) && ( ext != ".html" ) && ( ext != ".css" ) )
                    continue;

                foreach( PluginPageInfo page in pages )
                {
                    if( page.EmbeddedResourcePath == resourcePath )
                    {
                        found = true;
                        break;
                    }
                }
                if( !found )
                {
                    resourceMissingInPages.Add( resourcePath );
                }
            }

            if( !forceShowKnownResources && ( pageMissingInResources.Count == 0 ) && ( resourceMissingInPages.Count == 0 ) && ( misnamedPages.Count == 0 ) )
                return;


            StringBuilder builder = new();
            if( misnamedPages.Count != 0 )
            {
                StringBuilder title = new();
                title.AppendLine( $"-The following pages are misnamed" );
                title.AppendLine( $"-The name should be the path with '.'" );
                title.AppendLine( $"-replaced with '_'." );
                title.AppendLine( $"-" );
                title.AppendLine( $"    Current Name => Correct Name" );
                HelperFuncs.GetTitle( ref builder, title.ToString() );

                foreach( (string currName, string correctName) in misnamedPages )
                {
                    builder.AppendLine( $"    {currName} => {correctName}" );
                }
            }

            if( pageMissingInResources.Count != 0 )
            {
                if( builder.Length != 0 )
                {
                    builder.AppendLine( string.Empty );
                }
                HelperFuncs.GetTitle( ref builder, $"-Could not find {pageMissingInResources.Count} Pages data in resources" );
                foreach( string name in pageMissingInResources )
                {
                    builder.AppendLine( $"    {name}" );
                }
            }


            if( resourceMissingInPages.Count != 0 )
            {
                if( builder.Length != 0 )
                {
                    builder.AppendLine( string.Empty );
                }
                HelperFuncs.GetTitle( ref builder, $"-Could not find Page Definitions for {resourceMissingInPages.Count} resources" );
                foreach( string name in resourceMissingInPages )
                {
                    builder.AppendLine( $"    {name}" );
                }
            }

            if( ( pageMissingInResources.Count != 0 ) || ( resourceMissingInPages.Count != 0 ) )
            {
                if( builder.Length != 0 )
                {
                    builder.AppendLine( string.Empty );
                }
                HelperFuncs.GetTitle( ref builder, $"-Resource Paths in Assembly" );
                foreach( string? name in resourcePaths )
                {
                    builder.AppendLine( $"    {name}" );
                }
            }
            LogSeverity logSeverity = LogSeverity.Info;
            string severity = "Info";
            if( pageMissingInResources.Count > 0 )
            {
                severity = "Error";
                logSeverity = LogSeverity.Error;
            }
            else if( resourceMissingInPages.Count > 0 )
            {
                severity = "Warning";
                logSeverity = LogSeverity.Warn;
            }
            else if( misnamedPages.Count > 0 )
            {
                severity = "Warning";
                logSeverity = LogSeverity.Warn;
            }
            builder.AppendLine( $"--------------------------------------------------" );
            embyInterfaces.Logger().LogMultiline( $"----         {severity} loading page info          ----", logSeverity, builder );
        }

        public static bool PagesEqual( PluginPageInfo lhs, PluginPageInfo rhs )
        {
            bool retVal = true;

            retVal = retVal && lhs.Name == rhs.Name;
            retVal = retVal && lhs.DisplayName == rhs.DisplayName;
            retVal = retVal && lhs.EmbeddedResourcePath == rhs.EmbeddedResourcePath;
            retVal = retVal && lhs.EnableInMainMenu == rhs.EnableInMainMenu;
            retVal = retVal && lhs.EnableInUserMenu == rhs.EnableInUserMenu;
            retVal = retVal && lhs.MenuSection == rhs.MenuSection;
            retVal = retVal && lhs.FeatureId == rhs.FeatureId;
            retVal = retVal && lhs.MenuIcon == rhs.MenuIcon;
            retVal = retVal && lhs.IsMainConfigPage == rhs.IsMainConfigPage;

            return retVal;
        }

        public static List<PluginPageInfo> GeneratePages( object obj, HashSet<string> knownPagePrefixes, HashSet<string> mainMenuPages, Dictionary<string, (string menuSection, string displayName)> userPages, HashSet<string> userMenuPages, HashSet<string>? allowedExtensions = null )
        {
            allowedExtensions ??= new HashSet<string>() { ".css", ".js", ".html" };

            string ns = obj.GetType().Namespace;
            string[] resourcePaths = obj.GetType().Assembly.GetManifestResourceNames();

            int maxNumSeparators = 1;
            foreach( string currPrefix in knownPagePrefixes )
            {
                int currNum = currPrefix.Count( c => c == '.' );
                maxNumSeparators = Math.Max( maxNumSeparators, currNum );
            }

            bool isKnownPath( string path, int maxNumSeparators )
            {
                int separatorCount = 0;
                int pos = 0;
                while( separatorCount < maxNumSeparators )
                {
                    pos = path.IndexOf( '.', pos + 1 );
                    if( pos == -1 )
                        break;
                    string currPrefix = path.Substring( 0, pos );
                    if( knownPagePrefixes.Contains( currPrefix ) )
                        return true;
                    separatorCount++;
                }
                return false;
            }

            List<PluginPageInfo> retVal = [];

            foreach( string path in resourcePaths )
            {
                string ext = Path.GetExtension( path );
                if( !allowedExtensions.Contains( ext ) )
                {
                    continue;
                }

                if( !isKnownPath( path, maxNumSeparators + 1 ) )
                {
                    continue;
                }

                string pageName = EmbyHelperFuncs.GetExpectedNameForResourcePath( path, ns );
                PluginPageInfo currPage = new PluginPageInfo()
                {
                    Name = pageName,
                    EmbeddedResourcePath = path,
                    FeatureId = Feature.StaticId
                };

                if( mainMenuPages.Contains( pageName ) )
                {
                    currPage.EnableInMainMenu = true;
                }

                if( userPages.TryGetValue( pageName, out (string menuSection, string displayName) pageInfo ) )
                {
                    //currPage.MenuSection = pageInfo.menuSection;
                    currPage.DisplayName = pageInfo.displayName;
                    currPage.FeatureId = Feature.StaticId;
                }

                if( userMenuPages.Contains( pageName ) )
                {
                    currPage.EnableInUserMenu = true;
                }
                retVal.Add( currPage );
            }

            return retVal;
        }

        public static User? GetCurrentUser( IRequest? request, EmbyInterfaces embyInterfaces )
        {
            if( request == null || embyInterfaces == null )
            {
                return null;
            }

            User? user = embyInterfaces._sessionContext?.GetUser( request ) ?? null;
            if( user == null )
            {
                return null;
            }

            return user;
        }

        public static T? GetItem<T>( string itemId, ILibraryManager libManager )
             where T : BaseItem
        {
            if( libManager == null || string.IsNullOrWhiteSpace( itemId ) )
                return null;

            return libManager.GetItemById( itemId ) as T;
        }

        public static async Task<bool> RecomputeEpisodeNumbersAsync( Episode episode, string name, EmbyInterfaces embyInterfaces, CancellationToken cancellationToken )
        {
            Series? series = episode?.Series ?? null;
            if( episode == null || series == null || embyInterfaces == null || string.IsNullOrEmpty( episode.Path ) )
            {
                return false;
            }

            (int season, List<int> episodes)? expectedValuesPair = MediaInfo.ParseSeasonAndEpisodes( episode.Path );
            if( expectedValuesPair == null ) // should never happen
            {
                return false;
            }

            string fileName = Path.GetFileName( episode.Path );
            void logit( bool before, StringBuilder? builder )
            {
                if( builder == null )
                {
                    builder = new StringBuilder();
                    builder.AppendLine( $"Display Name: {name}" );
                    builder.AppendLine( $"Path: {fileName}" );
                }
                builder.AppendLine( $"{( before ? "Before" : "After" )} Recomputing Episode's Season and Episode Number:" );
                builder.AppendLine( $"    Season: {episode.ParentIndexNumber ?? -1}" );
                if( episode.IndexNumberEnd == null )
                    builder.AppendLine( $"    Episode: {episode.IndexNumber ?? -1}" );
                else
                    builder.AppendLine( $"    Episodes: {episode.IndexNumber ?? -1}-{episode.IndexNumberEnd}" );

                embyInterfaces.Logger().LogMultiline( "Forced Recompute of Episode Numbers", LogSeverity.Info, builder );
            }

            void ClearEpisodeValuesAndPersist( MetadataRefreshOptions updateOptions )
            {
                // 1. Optional: Delete existing .nfo file so Emby does not read stale <season>, <episode>, or <episodenumberend> tags
                string nfoPath = Path.ChangeExtension( episode.Path, ".nfo" );
                if( embyInterfaces.FileSystem().FileExists( nfoPath ) )
                {
                    embyInterfaces.FileSystem().DeleteFile( nfoPath );
                }

                episode.ParentIndexNumber = null;
                episode.IndexNumber = null;
                episode.IndexNumberEnd = null;
                episode.ProviderIds.Clear();

                embyInterfaces.LibraryManager().UpdateItem( episode, episode.GetParent(), ItemUpdateType.MetadataEdit, updateOptions );
            }

            bool NumbersMatchExpected( (int season, int? episodeNum, int? episodeNumEnd) expectedValues )
            {
                bool aOK = episode.ParentIndexNumber == expectedValues.season;
                aOK = aOK && episode.IndexNumber == expectedValues.episodeNum;
                aOK = aOK && episode.IndexNumberEnd == expectedValues.episodeNumEnd;
                return aOK;
            }

            (int season, int? episodeNum, int? episodeNumEnd) expectedValues = (expectedValuesPair.Value.season, null, null);
            if( expectedValuesPair.Value.episodes.Count() >= 1 )
            {
                expectedValues.episodeNum = expectedValuesPair.Value.episodes[ 0 ];
                expectedValues.episodeNumEnd = null;
            }
            if( expectedValuesPair.Value.episodes.Count() > 1 )
            {
                expectedValues.episodeNumEnd = expectedValuesPair.Value.episodes[ expectedValuesPair.Value.episodes.Count() - 1 ];
            }


            StringBuilder builder = new StringBuilder();
            builder.AppendLine( $"Display Name: {name}" );
            builder.AppendLine( $"Path: {fileName}" );
            builder.AppendLine( $"Expected Season and Episode Number:" );
            builder.AppendLine( $"    Season: {expectedValues.season}" );
            if( expectedValues.episodeNum != null && expectedValues.episodeNumEnd == null )
                builder.AppendLine( $"    Episode: {expectedValues.episodeNum}" );
            else if( expectedValues.episodeNum != null && expectedValues.episodeNumEnd != null )
                builder.AppendLine( $"    Episodes: {expectedValues.episodeNum}-{expectedValues.episodeNumEnd}" );

            logit( true, builder );

            var directoryService = new DirectoryService( embyInterfaces.FileSystem() );

            var localOnlyOptions = new MetadataRefreshOptions( directoryService )
            {
                MetadataRefreshMode = MetadataRefreshMode.ValidationOnly,
                ImageRefreshMode = MetadataRefreshMode.ValidationOnly,
                ReplaceAllMetadata = false,
                ForceSave = true
            };

            var fullReplaceOptions = new MetadataRefreshOptions( directoryService )
            {
                MetadataRefreshMode = MetadataRefreshMode.FullRefresh,
                ImageRefreshMode = MetadataRefreshMode.Default,
                ReplaceAllMetadata = true,
                ForceSave = true
            };

            var fillMissingOptions = new MetadataRefreshOptions( directoryService )
            {
                MetadataRefreshMode = MetadataRefreshMode.FullRefresh,
                ImageRefreshMode = MetadataRefreshMode.Default,
                ReplaceAllMetadata = false,
                ForceSave = true
            };

            SeriesDisplayOrder originalDisplayOrder = series.DisplayOrder;
            bool matchedProviderOrder = false;
            SeriesDisplayOrder[] displayOrdersToTry = new[]
            {
                SeriesDisplayOrder.Aired,
                SeriesDisplayOrder.Dvd,
                SeriesDisplayOrder.Absolute
            };

            try
            {
                try
                {
                    foreach( SeriesDisplayOrder displayOrder in displayOrdersToTry )
                    {
                        embyInterfaces.Logger().Debug( $"Attempting lookup by {displayOrder}" );

                        if( series.DisplayOrder != displayOrder )
                        {
                            series.DisplayOrder = displayOrder;
                            embyInterfaces.LibraryManager().UpdateItem( series, series.GetParent(), ItemUpdateType.MetadataEdit, localOnlyOptions );
                        }

                        ClearEpisodeValuesAndPersist( localOnlyOptions );
                        await episode.RefreshMetadata( fullReplaceOptions, cancellationToken ).ConfigureAwait( false );

                        if( NumbersMatchExpected( expectedValues ) )
                        {
                            embyInterfaces.Logger().Debug( $"    SUCCESS" );
                            matchedProviderOrder = true;
                            return true;
                        }
                        else
                        {
                            embyInterfaces.Logger().Debug( $"    NO MATCH" );
                        }
                    }
                }
                finally
                {
                    if( !matchedProviderOrder && series.DisplayOrder != originalDisplayOrder )
                    {
                        series.DisplayOrder = originalDisplayOrder;
                        embyInterfaces.LibraryManager().UpdateItem( series, series.GetParent(), ItemUpdateType.MetadataEdit, localOnlyOptions );
                    }
                }

                // 3. Recompute numbers locally from the filename (no remote provider fetch)
                embyInterfaces.Logger().Debug( $"Forcing via filename extracted values" );
                ClearEpisodeValuesAndPersist( localOnlyOptions );
                await episode.RefreshMetadata( localOnlyOptions, cancellationToken ).ConfigureAwait( false );

                if( !NumbersMatchExpected( expectedValues ) )
                {
                    episode.ParentIndexNumber = expectedValues.season;
                    episode.IndexNumber = expectedValues.episodeNum;
                    episode.IndexNumberEnd = expectedValues.episodeNumEnd;
                }


                // 4. Fetch online text/images using the newly computed filename numbers
                episode.Name = null;
                episode.Overview = null;
                episode.PremiereDate = null;
                embyInterfaces.LibraryManager().UpdateItem( episode, episode.GetParent(), ItemUpdateType.MetadataEdit, localOnlyOptions );

                await episode.RefreshMetadata( fillMissingOptions, cancellationToken ).ConfigureAwait( false );

                if( !NumbersMatchExpected( expectedValues ) )
                {
                    embyInterfaces.Logger().Debug( $"Forcing again since meta data provider wiped it out" );
                    episode.ParentIndexNumber = expectedValues.season;
                    episode.IndexNumber = expectedValues.episodeNum;
                    episode.IndexNumberEnd = expectedValues.episodeNumEnd;

                    embyInterfaces.LibraryManager().UpdateItem( episode, episode.GetParent(), ItemUpdateType.MetadataEdit, localOnlyOptions );
                }
            }
            finally
            {
                logit( false, null );
            }
            return NumbersMatchExpected( expectedValues );
        }
    }
}