define([
    'mainTabsManager',
    'toast',
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_AdminPages_AdminHelpers.js' }),
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_Helpers.js' }),
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_SeriesFilter.js' }),
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_SearchLocations.js' })
],
    function (mainTabsManager, toast, AdminHelpers, Helpers, SeriesFilter, SearchLocations) {
        'use strict';

        /** @type {number | undefined} */
        let pollTimer = undefined;
        function getFixValidationStatus() {
            return ApiClient.ajax({
                type: 'GET',
                url: ApiClient.getUrl('/Statistics2026/RepairValidationIssues/Status'),
                dataType: 'json'
            });
        }

        function startFixValidation() {
            return ApiClient.ajax({
                type: 'POST',
                url: ApiClient.getUrl('/Statistics2026/RepairValidationIssues/Start'),
                dataType: 'json'
            });
        }

        function renderStatus(view, snap) {
            const runBtn = view.querySelector('#repairValidationIssues');
            const box = view.querySelector('#repairValidationIssuesBox');
            const bar = view.querySelector('#repairValidationIssuesBar');
            const label = view.querySelector('#repairValidationIssuesStatus');

            if (!snap) return;

            const isRunning = snap.State === 'Running';
            runBtn.disabled = isRunning;

            if (snap.State === 'Idle' && !snap.CompletedUtc) {
                box.style.display = 'none';
                return;
            }

            box.style.display = 'block';
            const pct = Math.round(snap.Percent || 0);
            bar.value = pct;

            if (isRunning) {
                label.textContent = snap.Message ? `${snap.Message} (${pct}%)` : `Running (${pct}%)`;
            } else if (snap.State === 'Failed') {
                label.textContent = `Failed: ${snap.Error || snap.Message || 'Unknown error'}`;
            } else {
                label.textContent = snap.Message || snap.State;
            }
        }

        function refreshLoop(view) {
            if (pollTimer !== undefined) {
                clearTimeout(pollTimer);
                pollTimer = undefined;
            }

            getFixValidationStatus().then(function (snap) {
                renderStatus(view, snap);
                if (snap && snap.State === 'Running') {
                    pollTimer = setTimeout(function () {
                        refreshLoop(view);
                    }, 750);
                }
            }).catch(function () {
                // Back off slightly on transient errors while running
                pollTimer = setTimeout(function () {
                    refreshLoop(view);
                }, 2000);
            });
        }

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
                    view.querySelector('#numDaysFutureForMissing').value = config.tvSettings.numDaysFutureForMissing;
                    view.querySelector('#showSearchTheTVDB').checked = config.tvSettings.showSearchTheTVDB;
                    view.querySelector('#showFilteredMissingSummaries').checked = config.tvSettings.showFilteredMissingSummaries;
                }
            );

            Helpers.getUserPluginConfig().then(
                function (config) {
                    view.querySelector('#reportOnMissingSpecials').checked = config.tvSettings.reportOnMissingSpecials;

                    view.querySelector('#alwaysShowJustWatch').checked = config.tvSettings.alwaysShowJustWatch;
                    view.querySelector('#maxNumStreamingProviders').value = config.tvSettings.maxNumStreamingProviders;

                    view.querySelector('#showImages').checked = config.tvSettings.showImages;
                    view.querySelector('#numWatchedToReport').value = config.tvSettings.numWatchedToReport;
                    view.querySelector('#numTiedToReport').value = config.tvSettings.numTiedToReport;
                    view.querySelector('#numGenresToReport').value = config.tvSettings.numGenresToReport;
                    view.querySelector('#numActorsToReport').value = config.tvSettings.numActorsToReport;
                }
            );
        }

        /**
         * @template {(...args: any[]) => any} T
         * @param {T} func
         * @param {number} delay
         * @returns {(...args: Parameters<T>) => void}
         */
        function debounce(func, delay) {
            let timeout;

            /**
             * @this {any}
             * @param {...Parameters<T>} args
             */
            return function (...args) {
                clearTimeout(timeout);
                timeout = setTimeout(() => func.apply(this, args), delay);
            };
        }


        return function (view, params) {
            /** @type {any} */
            let seriesFilterWidget = null;
            /** @type {any} */
            let searchLocationsWidget = null;

            // init code here
            view.addEventListener('viewshow', async function (e) {
                await Helpers.initTabSystem(view, AdminHelpers.getTabHierarchy);

                loadPage(view, params);

                if (!seriesFilterWidget) {
                    seriesFilterWidget = new SeriesFilter(view, '#seriesFilter');
                }
                seriesFilterWidget.load();

                if (!searchLocationsWidget) {
                    searchLocationsWidget = new SearchLocations(view, '#searchLocations', {
                        label: 'URLS to search for missing TV Shows (one per line):',
                        settingsKey: 'tvSettings'
                    });
                }
                searchLocationsWidget.load();

                refreshLoop(view);
            });

            view.addEventListener('viewdestroy', function (e) {
                if (seriesFilterWidget) {
                    seriesFilterWidget.destroy();
                    seriesFilterWidget = null;
                }
                if (searchLocationsWidget) {
                    searchLocationsWidget.destroy();
                    searchLocationsWidget = null;
                }
            });

            view.addEventListener('viewhide', function (e) {
                clearTimeout(pollTimer);
            });

            view.querySelector('#numDaysFutureForMissing').addEventListener('input',
                function () {
                    ApiClient.getPluginConfiguration(Helpers.pluginId).then(
                        function (config) {
                            config.tvSettings.numDaysFutureForMissing = view.querySelector('#numDaysFutureForMissing').value;
                            ApiClient.updatePluginConfiguration(Helpers.pluginId, config);
                        }
                    );
                }
            );
            view.querySelector('#numDaysFutureForMissingHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Number of Days in the Future to list Upcoming Videos', 'How many days in the future should upcoming episodes and movies be searched for (limited by published schedules).');
                });

            view.querySelector('#showSearchTheTVDB').addEventListener('click',
                function () {
                    ApiClient.getPluginConfiguration(Helpers.pluginId).then(
                        function (config) {
                            config.tvSettings.showSearchTheTVDB = view.querySelector('#showSearchTheTVDB').checked;
                            ApiClient.updatePluginConfiguration(Helpers.pluginId, config);
                        }
                    );
                }
            );
            view.querySelector('#showSearchTheTVDBHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Search The TV DB', 'Enable searching for the media on The TV DB');
                });

            view.querySelector('#showFilteredMissingSummaries').addEventListener('click',
                function () {
                    ApiClient.getPluginConfiguration(Helpers.pluginId).then(
                        function (config) {
                            config.tvSettings.showFilteredMissingSummaries = view.querySelector('#showFilteredMissingSummaries').checked;
                            ApiClient.updatePluginConfiguration(Helpers.pluginId, config);
                        }
                    );
                }
            );
            view.querySelector('#showFilteredMissingSummariesHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Filtered Missing Summaries', 'For summaries of episodes missing, show the filtered results.');
                });

            view.querySelector('#reportOnMissingSpecials').addEventListener('click',
                function () {
                    Helpers.getUserPluginConfig().then(function (config) {
                        config.tvSettings.reportOnMissingSpecials = view.querySelector('#reportOnMissingSpecials').checked;
                        Helpers.updateUserPluginConfiguration(config);
                    });
                }
            );
            view.querySelector('#reportOnMissingSpecialsHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Report on Missing Specials', 'When analyzing missing episodes, check for episodes that are considered special (Season 0)');
                });

            view.querySelector('#alwaysShowJustWatch').addEventListener('click',
                function () {
                    Helpers.getUserPluginConfig().then(function (config) {
                        config.tvSettings.alwaysShowJustWatch = view.querySelector('#alwaysShowJustWatch').checked;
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

                        config.tvSettings.maxNumStreamingProviders = value;
                        Helpers.updateUserPluginConfiguration(config);
                    });
                }
            );
            view.querySelector('#maxNumStreamingProvidersHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Number of Streaming Providers', 'How many Streaming Providers to show when listing media');
                });

            view.querySelector('#numWatchedToReport').addEventListener('input',
                function () {
                    Helpers.getUserPluginConfig().then(function (config) {
                        const parsed = parseInt(view.querySelector('#numWatchedToReport').value);
                        const value = Number.isNaN(parsed) ? 5 : parsed;

                        config.tvSettings.numWatchedToReport = value;
                        Helpers.updateUserPluginConfiguration(config);
                    });
                }
            );
            view.querySelector('#numWatchedToReportHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Number of Watched Videos', 'The default is 5, but you can limit how many Watched Videos to report on');
                });

            view.querySelector('#showImages').addEventListener('click',
                function () {
                    Helpers.getUserPluginConfig().then(function (config) {
                        config.tvSettings.showImages = view.querySelector('#showImages').checked;
                        Helpers.updateUserPluginConfiguration(config);
                    });
                }
            );
            view.querySelector('#showImagesHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Show Images', 'In reports and summaries, show the images along with the titles');
                });

            view.querySelector('#numTiedToReport').addEventListener('input',
                function () {
                    Helpers.getUserPluginConfig().then(function (config) {
                        const parsed = parseInt(view.querySelector('#numTiedToReport').value);
                        const value = Number.isNaN(parsed) ? 5 : parsed;

                        config.tvSettings.numTiedToReport = value;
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

                        config.tvSettings.numGenresToReport = value;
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

                        config.tvSettings.numActorsToReport = value;
                        Helpers.updateUserPluginConfiguration(config);
                    });
                }
            );
            view.querySelector('#numActorsToReportHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Number of Actors', 'The default is 5, but when reporting a list of actors, how many should be shown?');
                });

            view.querySelector('#repairValidationIssues').addEventListener('click',
                function () {
                    Dashboard.showLoadingMsg();
                    view.querySelector('#repairValidationIssues').disabled = true;

                    startFixValidation().then(function (snap) {
                        renderStatus(view, snap);
                        refreshLoop(view);
                    }).catch(function () {
                        view.querySelector('#repairValidationIssues').disabled = false;
                    });

                    Dashboard.hideLoadingMsg();
                    toast('Play count reset');
                });

            view.querySelector('#repairValidationIssuesHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Repair Validation Issues', 'When the Emby database does not match the filename, or the NFO file doesnt match the filename your missing episodes will be off.  This will attempt to fix the problems.');
                });

        };
    }
);
