using MediaBrowser.Controller.Entities;
using ServiceStack;
using Statistics2026.Utilities;
using System.Collections.Concurrent;
using System.Text.Json;

namespace Statistics2026.Data
{
    public sealed partial class Statistics2026DB
    {
        public async Task AddAllMediaTaskImplAsync()
        {
            CheckIsValid( ECheckLevel.eUpdate );

            Logger().Debug( $"Starting Video Analysis" );

            SetProgress( 0 );
            List<Video> videoList = EmbyHelperFuncs.GetAllEpisodesAndMovies( null, LibraryManager() );
            SetProgress( 100 );

            if( videoList == null )
            {
                return;
            }

            CancellationToken token = _CancellationToken.GetValueOrDefault();
            token.ThrowIfCancellationRequested();

            double count = videoList.Count;
            int completedCount = 0;

            SetProgress( 0 );

            var sqlCmds = new List<SQLCmdDef>();
            var existing = new ConcurrentDictionary<string, bool>();
            sqlCmds.Add( GetDeleteAllInvalidCmd( videoList.ConvertAll( item => (BaseItem)item ), "Media", "ItemId" ) );

            if( videoList.Count != 0 )
            {
                using( _ = new AutoTimer( $"    Analyze Media - Getting Commands", Logger() ) )
                {
                    var results = new ConcurrentBag<(int index, List<SQLCmdDef?> cmds)>();

                    await HelperFuncs.ForEachAsync( Enumerable.Range( 0, videoList.Count ), HelperFuncs.maxWorkers(), token, async ( item, ct ) =>
                    {
                        await YieldIfHighPriorityActiveAsync( ct ).ConfigureAwait( false );
                        ct.ThrowIfCancellationRequested();

                        var cmds = new List<SQLCmdDef?>();

                        Video video = videoList[ item ];
                        if( video == null )
                            return;

                        if( !existing.TryAdd( video.Id.ToString(), true ) )
                            return;

                        var mediaInfo = MediaInfo.Create( Logger(), LibraryManager(), video );
                        if( ( mediaInfo == null ) || !mediaInfo.aOK )
                            return;

                        cmds.Add( AddMediaInfo( mediaInfo ) );
                        ct.ThrowIfCancellationRequested();

                        results.Add( (item, cmds) );

                        int currProgress = Interlocked.Increment( ref completedCount );
                        SetProgress( 80.0 * currProgress / count );

                        Logger().Debug( $"    Processed Video ({currProgress} of {count}) - {mediaInfo.DescriptiveName}" );
                    } ).ConfigureAwait( false );

                    sqlCmds.AddRange( results
                        .OrderBy( item => item.index )
                        .SelectMany( item => item.cmds )
                        .Where( cmd => cmd != null )
                        .Select( cmd => cmd! ) );
                }
            }

            token.ThrowIfCancellationRequested();

            using( _ = new AutoTimer( $"    Analyze Media - Executing Commands", Logger() ) )
            {
                SetProgress( 80 );
                await ExecuteCommandsAsync( sqlCmds ).ConfigureAwait( false );
                SetProgress( 100 );
                Logger().Debug( $"Finished Media Analysis" );
            }
        }

        public SQLCmdDef? AddMediaInfo( MediaInfo mediaInfo )
        {
            CheckIsValid( ECheckLevel.eUpdate );

            if( mediaInfo == null || !mediaInfo.aOK )
            {
                Logger().Error( $"AddMediaInfo '{mediaInfo?.SortName}': is missing ItemId" );
                return null;
            }

            string sql =
                "INSERT INTO Media \n" +
                "(\n" +
                    "  ItemId\n" +
                    ", PrimaryName\n" +
                    ", SortName\n" +
                    ", SecondaryName\n" +
                    ", StartYear\n" +
                    ", IsEpisode\n" +
                    ", IsTVSpecial\n" +
                    ", SeriesId\n" +
                    ", Season\n" +
                    ", Episode\n" +
                    ", NumEpisodes\n" +
                    ", ResolutionBase\n" +
                    ", ResolutionWidth\n" +
                    ", ResolutionHeight\n" +
                    ", Codec\n" +
                    ", DolbyVisionProfile\n" +
                    ", SubtitleCodec\n" +
                    ", SubtitleCodecBinary\n" +
                    ", StudioNames \n" +
                    ", Genres \n" +
                    ", ActorIds \n" +
                    ", ServerLocation\n" +
                    ", FileSize\n" +
                    ", ImageUrl\n" +
                    ", RunTimeTicks\n" +
                    ", Rating\n" +
                    ", TotalBitrate\n" +
                    ", PremiereDate\n" +
                    ", DateAdded\n" +
                    ", Validation\n" +
                ")\n" +
                " VALUES \n" +
                "(\n" +
                    "  @ItemId\n" +
                    ", @PrimaryName\n" +
                    ", @SortName\n" +
                    ", @SecondaryName\n" +
                    ", @StartYear\n" +
                    ", @IsEpisode\n" +
                    ", @IsTVSpecial\n" +
                    ", @SeriesId\n" +
                    ", @Season\n" +
                    ", @Episode\n" +
                    ", @NumEpisodes\n" +
                    ", @ResolutionBase\n" +
                    ", @ResolutionWidth\n" +
                    ", @ResolutionHeight\n" +
                    ", @Codec\n" +
                    ", @DolbyVisionProfile\n" +
                    ", @SubtitleCodec\n" +
                    ", @SubtitleCodecBinary\n" +
                    ", @StudioNames \n" +
                    ", @Genres \n" +
                    ", @ActorIds \n" +
                    ", @ServerLocation\n" +
                    ", @FileSize\n" +
                    ", @ImageUrl\n" +
                    ", @RunTimeTicks\n" +
                    ", @Rating\n" +
                    ", @TotalBitrate\n" +
                    ", @PremiereDate\n" +
                    ", @DateAdded\n" +
                    ", @Validation\n" +
               ")\n" +
                " ON CONFLICT(ItemId) \n" +
                " DO UPDATE \n" +
                " SET \n" +
                    "  PrimaryName=@PrimaryName\n" +
                    ", SortName=@SortName\n" +
                    ", SecondaryName=@SecondaryName\n" +
                    ", StartYear=@StartYear\n" +
                    ", IsEpisode=@IsEpisode\n" +
                    ", IsTVSpecial=@IsTVSpecial\n" +
                    ", SeriesId=@SeriesId\n" +
                    ", Season=@Season\n" +
                    ", Episode=@Episode\n" +
                    ", NumEpisodes=@NumEpisodes\n" +
                    ", ResolutionBase=@ResolutionBase\n" +
                    ", ResolutionWidth=@ResolutionWidth\n" +
                    ", ResolutionHeight=@ResolutionHeight\n" +
                    ", Codec=@Codec\n" +
                    ", DolbyVisionProfile=@DolbyVisionProfile\n" +
                    ", SubtitleCodec=@SubtitleCodec\n" +
                    ", SubtitleCodecBinary=@SubtitleCodecBinary\n" +
                    ", StudioNames=@StudioNames \n" +
                    ", Genres=@Genres \n" +
                    ", ActorIds=@ActorIds \n" +
                    ", ServerLocation=@ServerLocation\n" +
                    ", FileSize=@FileSize\n" +
                    ", ImageUrl=@ImageUrl\n" +
                    ", RunTimeTicks=@RunTimeTicks\n" +
                    ", Rating=@Rating\n" +
                    ", TotalBitrate=@TotalBitrate\n" +
                    ", PremiereDate=@PremiereDate\n" +
                    ", DateAdded=@DateAdded" +
                    ", Validation=@Validation\n"
                    ;

            var retVal = new SQLCmdDef( sql,
            [
                ("@ItemId", mediaInfo.ItemId),
                ("@PrimaryName", mediaInfo.PrimaryName),
                ("@SortName", mediaInfo.SortName),
                ("@SecondaryName", mediaInfo.SecondaryName),
                ("@StartYear", mediaInfo.StartYear),
                ("@IsEpisode", mediaInfo.IsEpisode),
                ("@IsTVSpecial", mediaInfo.IsTVSpecial),
                ("@SeriesId", mediaInfo.SeriesId),
                ("@Season", mediaInfo.Season),
                ("@Episode", mediaInfo.Episode),
                ("@NumEpisodes", mediaInfo.NumEpisodes),
                ("@ResolutionBase", mediaInfo.ResolutionBase),
                ("@ResolutionWidth", mediaInfo.ResolutionWidth),
                ("@ResolutionHeight", mediaInfo.ResolutionHeight),
                ("@Codec", mediaInfo.Codec),
                ("@DolbyVisionProfile", mediaInfo.DolbyVisionProfile),
                ("@SubtitleCodec", mediaInfo.SubtitleCodec),
                ("@SubtitleCodecBinary", mediaInfo.SubtitleCodecBinary),
                ("@StudioNames", JsonSerializer.Serialize(mediaInfo.StudioNames)),
                ("@Genres", JsonSerializer.Serialize(mediaInfo.Genres)),
                ("@ActorIds", JsonSerializer.Serialize(mediaInfo.ActorIds)),
                ("@ServerLocation", mediaInfo.ServerLocation),
                ("@FileSize", mediaInfo.FileSize),
                ("@ImageUrl",  mediaInfo.ImageUrl ?? string.Empty ),
                ("@RunTimeTicks", mediaInfo.RunTimeTicks),
                ("@Rating", mediaInfo.Rating),
                ("@TotalBitrate", mediaInfo.TotalBitrate),
                ("@PremiereDate", HelperFuncs.ToDateTimeParamValue( mediaInfo.PremiereDate ) ),
                ("@DateAdded", HelperFuncs.ToDateTimeParamValue( mediaInfo.DateAdded ) ),
                ("@Validation", mediaInfo.Validation.IsEmpty() ? null : mediaInfo.Validation ),
            ] );

            return retVal;
        }
    }
}
