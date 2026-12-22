define([
    'mainTabsManager',
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_AdminPages_AdminHelpers.js' }),
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_Helpers.js' }),
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_CollectionFilter.js' }),
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_SearchLocations.js' })
],
    function (mainTabsManager, AdminHelpers, Helpers, CollectionFilter, SearchLocations) {
        'use strict';

        function stripSuffixFromList(str, suffixes) {
            for (const suffix of suffixes) {
                if (str.endsWith(suffix)) {
                    return str.slice(0, -suffix.length);
                }
            }
            return str;
        }

        function loadPage(view, params) {
            ApiClient.getPluginConfiguration(Helpers.pluginId).then(
                function (config) {
                    view.querySelector('#showSearchTheMovieDB').checked = config.movieSettings.showSearchTheMovieDB;
                    view.querySelector('#numDaysForMovieStreaming').value = config.movieSettings.numDaysForMovieStreaming;
                    view.querySelector('#showFilteredMissingSummaries').checked = config.movieSettings.showFilteredMissingSummaries;
                }
            );

            Helpers.getUserPluginConfig().then(
                function (config) {
                    view.querySelector('#alwaysShowJustWatch').checked = config.movieSettings.alwaysShowJustWatch;
                    view.querySelector('#maxNumStreamingProviders').value = config.movieSettings.maxNumStreamingProviders;

                    view.querySelector('#showImages').checked = config.movieSettings.showImages;
                    view.querySelector('#numWatchedToReport').value = config.movieSettings.numWatchedToReport;
                    view.querySelector('#numTiedToReport').value = config.movieSettings.numTiedToReport;
                    view.querySelector('#numGenresToReport').value = config.movieSettings.numGenresToReport;
                    view.querySelector('#numActorsToReport').value = config.movieSettings.numActorsToReport;
                }
            );
        }

        return function (view, params) {
            /** @type {any} */
            let collectionFilterWidget = null;

            /** @type {any} */
            let searchLocationsWidget = null;

            // init code here
            view.addEventListener('viewshow', async function (e) {
                await Helpers.initTabSystem(view, AdminHelpers.getTabHierarchy);

                loadPage(view, params);

                if (!collectionFilterWidget) {
                    collectionFilterWidget = new CollectionFilter(view, '#collectionFilter');
                }
                collectionFilterWidget.load();

                if (!searchLocationsWidget) {
                    searchLocationsWidget = new SearchLocations(view, '#searchLocations', {
                        label: 'URLS to search for missing Movies (one per line):',
                        settingsKey: 'movieSettings'
                    });
                }
                searchLocationsWidget.load();
            });

            view.addEventListener('viewhide', function (e) {

            });

            view.addEventListener('viewdestroy', function (e) {
                if (collectionFilterWidget) {
                    collectionFilterWidget.destroy();
                    collectionFilterWidget = null;
                }
                if (searchLocationsWidget) {
                    searchLocationsWidget.destroy();
                    searchLocationsWidget = null;
                }
            });

            view.querySelector('#numDaysForMovieStreaming').addEventListener('input',
                function () {
                    ApiClient.getPluginConfiguration(Helpers.pluginId).then(
                        function (config) {
                            config.movieSettings.numDaysForMovieStreaming = view.querySelector('#numDaysForMovieStreaming').value;
                            ApiClient.updatePluginConfiguration(Helpers.pluginId, config);
                        }
                    );
                }
            );
            view.querySelector('#numDaysForMovieStreamingHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Number of Days after the Premiere', 'Since digital availability is usually some time after the known release date, how many days to wait before showing a movie as missing? This number also has an effect on reporting if a movie is missing from a collection. If the movie is available for streaming, this number is ignored for showing search or not.');
                });

            view.querySelector('#showSearchTheMovieDB').addEventListener('click',
                function () {
                    ApiClient.getPluginConfiguration(Helpers.pluginId).then(
                        function (config) {
                            config.movieSettings.showSearchTheMovieDB = view.querySelector('#showSearchTheMovieDB').checked;
                            ApiClient.updatePluginConfiguration(Helpers.pluginId, config);
                        }
                    );
                }
            );
            view.querySelector('#showSearchTheMovieDBHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Search The Movie DB', 'Enable searching for the media on The Movie DB');
                });

            view.querySelector('#showFilteredMissingSummaries').addEventListener('click',
                function () {
                    ApiClient.getPluginConfiguration(Helpers.pluginId).then(
                        function (config) {
                            config.movieSettings.showFilteredMissingSummaries = view.querySelector('#showFilteredMissingSummaries').checked;
                            ApiClient.updatePluginConfiguration(Helpers.pluginId, config);
                        }
                    );
                }
            );
            view.querySelector('#showFilteredMissingSummariesHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Filtered Missing Summaries', 'For summaries of movies missing, show the filtered results.');
                });

            view.querySelector('#alwaysShowJustWatch').addEventListener('click',
                function () {
                    Helpers.getUserPluginConfig().then(function (config) {
                        config.movieSettings.alwaysShowJustWatch = view.querySelector('#alwaysShowJustWatch').checked;
                        Helpers.updateUserPluginConfiguration(config);
                    });
                }
            );
            view.querySelector('#alwaysShowJustWatchHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Always Show Just Watch', 'When listing media streaming services always show a link for the Just Watch website');
                });

            view.querySelector('#maxNumStreamingProviders').addEventListener('input',
                function () {
                    Helpers.getUserPluginConfig().then(function (config) {
                        const parsed = parseInt(view.querySelector('#maxNumStreamingProviders').value);
                        const value = Number.isNaN(parsed) ? 3 : parsed;

                        config.movieSettings.maxNumStreamingProviders = value;
                        Helpers.updateUserPluginConfiguration(config);
                    });
                }
            );
            view.querySelector('#maxNumStreamingProvidersHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Number of Streaming Providers', 'How many Streaming Providers to show when listing media');
                });

            view.querySelector('#showImages').addEventListener('click',
                function () {
                    Helpers.getUserPluginConfig().then(function (config) {
                        config.movieSettings.showImages = view.querySelector('#showImages').checked;
                        Helpers.updateUserPluginConfiguration(config);
                    });
                }
            );
            view.querySelector('#showImagesHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Show Images', 'In reports and summaries, show the images along with the titles');
                });

            view.querySelector('#numWatchedToReport').addEventListener('input',
                function () {
                    Helpers.getUserPluginConfig().then(function (config) {
                        const parsed = parseInt(view.querySelector('#numWatchedToReport').value);
                        const value = Number.isNaN(parsed) ? 5 : parsed;

                        config.movieSettings.numWatchedToReport = value;
                        Helpers.updateUserPluginConfiguration(config);
                    });
                }
            );
            view.querySelector('#numWatchedToReportHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Number of Watched Movies', 'The default is 5, but you can limit how many Watched Movies to report on');
                });

            view.querySelector('#numTiedToReport').addEventListener('input',
                function () {
                    Helpers.getUserPluginConfig().then(function (config) {
                        const parsed = parseInt(view.querySelector('#numTiedToReport').value);
                        const value = Number.isNaN(parsed) ? 5 : parsed;

                        config.movieSettings.numTiedToReport = value;
                        Helpers.updateUserPluginConfiguration(config);
                    });
                }
            );
            view.querySelector('#numTiedToReportHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Number of Tied Videos', 'The default is 5, but when reporting a list of media, and the value is tied how many do you want to show?');
                });

            view.querySelector('#numGenresToReport').addEventListener('input',
                function () {
                    Helpers.getUserPluginConfig().then(function (config) {
                        const parsed = parseInt(view.querySelector('#numGenresToReport').value);
                        const value = Number.isNaN(parsed) ? 5 : parsed;

                        config.movieSettings.numGenresToReport = value;
                        Helpers.updateUserPluginConfiguration(config);
                    });
                }
            );
            view.querySelector('#numGenresToReportHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Number of Genres', 'The default is 5, but when reporting a list of genres, how many should be shown?');
                });

            view.querySelector('#numActorsToReport').addEventListener('input',
                function () {
                    Helpers.getUserPluginConfig().then(function (config) {
                        const parsed = parseInt(view.querySelector('#numActorsToReport').value);
                        const value = Number.isNaN(parsed) ? 5 : parsed;

                        config.movieSettings.numActorsToReport = value;
                        Helpers.updateUserPluginConfiguration(config);
                    });
                }
            );
            view.querySelector('#numActorsToReportHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Number of Actors', 'The default is 5, but when reporting a list of actors, how many should be shown?');
                });
        };
    }
);

