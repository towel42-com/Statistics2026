using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Model.Logging;
using ServiceStack;
using SQLitePCL;
using SQLitePCL.pretty;
using Statistics2026;
using Statistics2026.Configuration;
using Statistics2026.Utilities;
using System.Data.Common;
using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Statistics2026.Responses
{
    public class HtmlJsonResponse
    {
        public string html { get; set; } = string.Empty;
        public string error { get; set; } = string.Empty;
    }

    public class SeriesFilterResponse
    {
        public string SeriesId { get; set; } = string.Empty;
        public bool TrackSeries { get; set; } = false;
        public bool TrackSpecials { get; set; } = false;

        public string Name { get; set; } = string.Empty;
        public string SortName { get; set; } = string.Empty;
        public int PremiereYear { get; set; } = -1;
        public int MinSeason { get; set; } = -1;
        public int MaxSeason { get; set; } = -1;

        public bool HasSpecials { get; set; } = false;
        public int NumSeasons { get; set; } = 0;

        public string key()
        {
            string retVal = SortName;
            if( PremiereYear > 0 )
            {
                retVal += "_" + PremiereYear.ToString();
            }
            return retVal;
        }
    }

    public class GetDatabaseStatusReponse
    {
        public GetDatabaseStatusReponse() { }
        public GetDatabaseStatusReponse( PluginConfiguration config, EmbyInterfaces embyInterfaces )
        {
            BuildDate = config.BuildDate;
            Version = config.Version;
            DBStateOK = Plugin.Instance?.IsDBStateSet( EDBState.eFullyInitialized ) ?? false;
            DBState = Plugin.Instance?.DBStateString() ?? EDBState.eEmpty.ToPrettyString();
            DBStateMessage = Plugin.Instance?.DBStateMessageAsync().GetAwaiter().GetResult() ?? EDBState.eEmpty.ToPrettyString();
            DBIsRunning = TaskDef.IsStatistics2026TaskRunning( embyInterfaces, false );
        }
        public string BuildDate { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;
        public string DBState { get; set; } = string.Empty;
        public string DBStateMessage { get; set; } = string.Empty;
        public bool DBStateOK { get; set; } = false;
        public bool DBIsRunning { get; set; } = false;
    }

    public class GetTVSeriesProgressResponse
    {
        public string Name { get; set; } = string.Empty;
        public string ItemUrl { get; set; } = string.Empty;
        public string SeriesId { get; set; } = string.Empty;
        public int PremiereYear { get; set; } = -1;

        public PercentValue Episodes { get; set; } = new PercentValue();
        public PercentValue Specials { get; set; } = new PercentValue();

        private double _score = 0.0;
        public double Score
        {
            get => _score;
            set
            {
                _score = value;
                ScoreStr = _score.ToString( "F1" );
            }
        }
        public string ScoreStr { get; set; } = string.Empty;
        public string SeriesStatus { get; set; } = string.Empty;
    }
   
}
