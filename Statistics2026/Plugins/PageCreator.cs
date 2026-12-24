//#if DEBUG
//#define DEBUG_PLUGIN
//#endif

using MediaBrowser.Model.Plugins;
using ServiceStack;
using Statistics2026.Features;
using System.Text;

namespace Statistics2026
{
    class PageCreator
    {
        public StringBuilder StringBuilder { set; get; } = new StringBuilder();

        private bool _beenConfigured = false;
        private string _prefix = string.Empty;
        private string _resourcePath = string.Empty;

        private HashSet<string> _knownPagePrefixes = new HashSet<string>();
        private HashSet<string> _mainMenuPages = new HashSet<string>();

        private string _mainConfigPageBase = string.Empty;
        private string _mainConfigPageHtml = string.Empty;
        private string _mainConfigPageJS = string.Empty;
        private Dictionary<string, string> _userPages = new Dictionary<string, string>();
        private HashSet<string> _userMenuPages = new HashSet<string>();
        HashSet<string> _allowedFilesAndExtensions = new HashSet<string>();

        string _pageName = string.Empty;
        string _displayName = string.Empty;
        private bool _isUserPage = false;

        private void init()
        {
            _beenConfigured = Plugin.Instance!.Configuration.configSettings.beenConfigured;

            _knownPagePrefixes = new HashSet<string>()
                    {
                        $"{_prefix}.Resources",
                        $"{_prefix}.Pages",
                        $"tabulator"
                    };

            _mainMenuPages = new HashSet<string>()
                {
                    $"{_prefix}_Pages_AdminPages_System_SystemSummary"
                };

            _mainConfigPageBase = $"{_prefix}.Pages.Config.Setup";
            _mainConfigPageHtml = $"{_mainConfigPageBase}.html";
            _mainConfigPageJS = $"{_mainConfigPageBase}.js";

            _userPages = new Dictionary<string, string>()
                {
                    { $"{_prefix}_Pages_UserPages_UserSummary",  Constants.DescriptivePluginName},
                    { $"{_prefix}_Pages_UserPages_MovieSummary", "Movie Summary"},
                    { $"{_prefix}_Pages_UserPages_CollectionsTable", "Collections"},
                    { $"{_prefix}_Pages_UserPages_MovieTable", "Movies"},
                    { $"{_prefix}_Pages_UserPages_TVSummary", "TV Summary"},
                    { $"{_prefix}_Pages_UserPages_SeriesTable", "Series"},
                    { $"{_prefix}_Pages_UserPages_EpisodeTable", "Episodes"},
                    { $"{_prefix}_Pages_UserPages_TVSeriesProgress", "TV Progress"},
                    { $"{_prefix}_Pages_UserPages_UserReportSettings", "Settings"}
                };

            _userMenuPages = new HashSet<string>()
                {
                    $"{_prefix}_Pages_UserPages_UserSummary"
                };

            _allowedFilesAndExtensions = new HashSet<string>()
                {
                    ".css",
                    ".js",
                    ".html",
                };
        }

        public PageCreator( string prefix, string resourcePath )
        {
            _prefix = prefix;
            _resourcePath = resourcePath;

            init();
        }

        public (PluginPageInfo? page, bool isMainConfigPage ) CreatePage()
        {
            if( !isPathAllowed( _resourcePath ) )
            {
                //StringBuilder.AppendLine( $"Skipping embedded file: {_resourcePath}" );
                return (null, false);
            }

            determineNamesForPath();
            StringBuilder.AppendLine( $"Adding Embedded File/Page: {_resourcePath} - {_pageName} " );
            PluginPageInfo currPage = new PluginPageInfo()
            {
                EmbeddedResourcePath = _resourcePath,
                Name = _pageName,
                DisplayName = _displayName,
                EnableInMainMenu = isMainMenuPage(),
                EnableInUserMenu = isUserMenuPage(),
                MenuSection = null,
                FeatureId = Feature.StaticId,
                MenuIcon = string.Empty,
                IsMainConfigPage = isMainConfigPage() || isMainMenuPage() || isUserMenuPage()
            };

            getPageDebugInfo( currPage );

            return (currPage, isMainConfigPage());
        }

        void addAttribute( string attributeName, ref bool hasAttribute )
        {
            if( !hasAttribute )
                StringBuilder.Append( "    Attributes: " );
            else
                StringBuilder.Append( ", " );
            hasAttribute = true;
            StringBuilder.Append( attributeName );
        }

        private void getPageDebugInfo( PluginPageInfo page )
        {
            bool hasAttribute = false;

            if( page.IsMainConfigPage )
            {
                addAttribute( "Main Config Page", ref hasAttribute );
            }
            if( page.EnableInMainMenu )
            {
                addAttribute( "Menu Page", ref hasAttribute );
            }
            if( _isUserPage )
            {
                addAttribute( "User Page", ref hasAttribute );
            }
            if( page.EnableInUserMenu )
            {
                addAttribute( "User Menu Page", ref hasAttribute );
            }

            if( hasAttribute )
                StringBuilder.AppendLine();
        }

        public static string GetExpectedNameForResourcePath( string path, string ns )
        {
            while( path.StartsWith( ns + "_" ) )
            {
                path = path.Substring( ns.Length + 1 );
            }

            string ext = Path.GetExtension( path );
            if( ext == ".html" )
                ext = "";
            string baseName = Path.GetFileNameWithoutExtension( path );

            string retVal = baseName.Replace( ".", "_" ) + ext;
            if( !retVal.StartsWith( ns + "_" ) )
                retVal = $"{ns}_{retVal}";
            return retVal;
        }

        public string GetExpectedNameForResourcePath()
        {
            return GetExpectedNameForResourcePath( _resourcePath, _prefix );
        }

        public string GetComputedDisplayName()
        {
            string ext = Path.GetExtension( _resourcePath );
            if( ext != ".html" )
                return string.Empty;

            string retVal = Path.ChangeExtension( _resourcePath, "" );
            if( retVal.EndsWith( "." ) )
                retVal = retVal.Substring( 0, retVal.Length - 1 );

            int pos = retVal.LastIndexOf( '.' );
            if( pos != -1 )
            {
                retVal = retVal.Substring( pos + 1 );
            }
            return retVal.SplitCamelCase();
        }

        private void determineNamesForPath()
        {
            _pageName = GetExpectedNameForResourcePath();
            _isUserPage = false;
            if( isMainConfigPage() || isMainMenuPage() || isUserMenuPage() )
            {
                _displayName = Constants.DescriptivePluginName;
            }
            else if( !_userPages.TryGetValue( _pageName, out _displayName ) )
            {
                _displayName = GetComputedDisplayName();
            }
            else
            {
                _isUserPage = true;
            }
        }

        private bool isUserMenuPage()
        {
            return _userMenuPages.Contains( _pageName );
        }

        private bool isMainMenuPage()
        {
            if( Plugin.Instance!.Configuration.configSettings.beenConfigured )
                return _mainMenuPages.Contains( _pageName );
            else
                return isMainConfigPage();
        }

        private bool isMainConfigPage()
        {
            bool retVal = _resourcePath == _mainConfigPageHtml;
            return retVal;
        }

        private bool isPathAllowed( string path )
        {
            string ext = Path.GetExtension( path );

            if( !_beenConfigured )
            {
                if( path.Contains( ".AdminPages." ) || path.Contains( ".UserPages." ) )
                {
                    return false;
                }

                if( !path.StartsWith( $"{_prefix}.Pages.Config" ) && ext != ".js" && ext != ".css" )
                {
                    return false;
                }
            }

            int maxNumSeparators = 1;
            foreach( string currPrefix in _knownPagePrefixes )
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
                    if( _knownPagePrefixes.Contains( currPrefix ) )
                        return true;
                    separatorCount++;
                }
                return false;
            }

            if( !_allowedFilesAndExtensions.Contains( path ) && !_allowedFilesAndExtensions.Contains( ext ) )
            {
                return false;
            }

            if( !isKnownPath( path, maxNumSeparators + 1 ) )
            {
                return false;
            }

            return true;
        }
    }
}
