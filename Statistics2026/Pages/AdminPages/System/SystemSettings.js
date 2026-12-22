define([
    'mainTabsManager',
    'toast',
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_AdminPages_AdminHelpers.js' }),
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_Helpers.js' })
],
    function (mainTabsManager, toast, AdminHelpers, Helpers) {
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
                    view.querySelector('#disableOODChecks').checked = config.systemSettings.disableOODChecks;
                    view.querySelector('#showDebugInfo').checked = config.systemSettings.showDebugInfo;
                    view.querySelector('#showDiagnosticInfo').checked = config.systemSettings.showDiagnosticInfo;
                    view.querySelector('#showLastRunInfo').checked = config.systemSettings.showLastRunInfo;
                    view.querySelector('#numMostActive').value = config.systemSettings.numMostActiveUsers;
                    view.querySelector('#playCountDivider').value = config.systemSettings.playCountDivider;
                    view.querySelector('#showUnknownDVProfiles').checked = config.systemSettings.showUnknownDVProfiles;
                    view.querySelector('#showAllResolutions').checked = config.systemSettings.showAllResolutions;
                }
            );
        }

        return function (view, params) {
            // init code here
            view.addEventListener('viewshow', async function (e) {
                await Helpers.initTabSystem(view, AdminHelpers.getTabHierarchy);

                loadPage(view, params);

                var isDebugLoggingEnabled = await Helpers.isDebugLoggingEnabled();
                view.querySelector('#showDiagnosticInfo').disabled = !isDebugLoggingEnabled;

                let taskKeys =
                    [
                        'Statistics2026CalculateStatsTask',   // This is the main task that runs all the other tasks
                        'Statistics2026_Pages_CollectionsTask',
                        'Statistics2026_Pages_MediaTask',
                        'Statistics2026_Pages_MissingEpisodesTask',
                        'Statistics2026_Pages_MissingMoviesTask',
                        'Statistics2026_Pages_PeopleTask',
                        'Statistics2026_Pages_SeriesTask',
                        'Statistics2026_Pages_StreamingProvidersTask',
                        'Statistics2026_Pages_UsersTask',
                        'Statistics2026_Pages_UserWatchedDataTask'
                    ];

                Helpers.startTaskPolling(view,
                    {
                        taskKeys: taskKeys,
                        uiTargets: [
                            { buttonId: 'resetPlayCount', statusId: 'resetPlayCountStatus' },
                            { buttonId: 'resetDBState', statusId: 'resetDBStateStatus' }
                        ],
                        pollIntervalMs: 5000
                    }
                );
            });

            view.addEventListener('viewhide', function () {
                Helpers.stopTaskPolling();
            });

            view.addEventListener('viewdestroy', function (e) {

            });

            view.querySelector('#disableOODChecks').addEventListener('click',
                function () {
                    ApiClient.getPluginConfiguration(Helpers.pluginId).then(
                        function (config) {
                            config.systemSettings.disableOODChecks = view.querySelector('#disableOODChecks').checked;
                            ApiClient.updatePluginConfiguration(Helpers.pluginId, config);
                        }
                    );
                }
            );
            view.querySelector('#disableOODChecksHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Disable Out of Date Checking', 'Normally on startup as well as when media or users are changed, a scan is done. If you are doing lots of additions, you can turn this off.');
                }
            );

            view.querySelector('#showDebugInfo').addEventListener('click',
                function () {
                    ApiClient.getPluginConfiguration(Helpers.pluginId).then(
                        function (config) {
                            config.systemSettings.showDebugInfo = view.querySelector('#showDebugInfo').checked;
                            ApiClient.updatePluginConfiguration(Helpers.pluginId, config);
                        }
                    );
                    view.querySelector('#showDiagnosticInfo').disabled = !view.querySelector('#showDebugInfo').checked;
                }
            );
            view.querySelector('#showDebugInfoHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Show Debug Info', 'More information is reported on the pages.');
                }
            );

            view.querySelector('#showDiagnosticInfo').addEventListener('click',
                function () {
                    ApiClient.getPluginConfiguration(Helpers.pluginId).then(
                        function (config) {
                            config.systemSettings.showDiagnosticInfo = view.querySelector('#showDiagnosticInfo').checked;
                            ApiClient.updatePluginConfiguration(Helpers.pluginId, config);
                        }
                    );
                }
            );
            view.querySelector('#showDiagnosticInfoHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Show Diagnostic Info', 'Verbose Diagnostic information is reported when debug info is enabled.. Only available when debug logging is enabled');
                }
            );

            view.querySelector('#resetPlayCount').addEventListener('click',
                function () {
                    Dashboard.showLoadingMsg();
                    ApiClient.getPluginConfiguration(Helpers.pluginId).then(
                        async function (config) {
                            config.systemSettings.resetPlayCount = true;
                            view.querySelector('#resetPlayCount').disabled = true;
                            view.querySelector('#resetDBState').disabled = true;
                            await ApiClient.updatePluginConfiguration(Helpers.pluginId, config);
                            view.querySelector('#resetPlayCount').disabled = false;
                            view.querySelector('#resetDBState').disabled = false;
                            loadPage(view, params);
                        }
                    );
                    Dashboard.hideLoadingMsg();
                    toast('Play count reset');
                }
            );

            view.querySelector('#resetPlayCountHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Reset Play Count', 'When computing the user watch data, reset the playcount to the default value (typically 1), and show Administrators as watched for every video. This settings resets to false after the Reset has occured.');
                }
            );

            view.querySelector('#showLastRunInfo').addEventListener('click',
                function () {
                    ApiClient.getPluginConfiguration(Helpers.pluginId).then(
                        async function (config) {
                            config.systemSettings.showLastRunInfo = view.querySelector('#showLastRunInfo').checked;
                            ApiClient.updatePluginConfiguration(Helpers.pluginId, config);
                        }
                    );
                }
            );
            view.querySelector('#showLastRunInfoHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Show Last Run Info', "Each page will show a summary of each analysis' last run");
                }
            );

            view.querySelector('#resetDBState').addEventListener('click',
                function () {
                    Dashboard.showLoadingMsg();
                    ApiClient.getPluginConfiguration(Helpers.pluginId).then(
                        async function (config) {
                            config.systemSettings.resetDBState = true
                            view.querySelector('#resetPlayCount').disabled = true;
                            view.querySelector('#resetDBState').disabled = true;
                            await ApiClient.updatePluginConfiguration(Helpers.pluginId, config);
                            view.querySelector('#resetPlayCount').disabled = false;
                            view.querySelector('#resetDBState').disabled = false;
                            loadPage(view, params);
                        }
                    );
                    Dashboard.hideLoadingMsg();
                    toast('Database State reset');
                }
            )
            view.querySelector('#resetDBStateHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Reset Database State', 'Next time any analysis or reporting is done, recompute the database state. This settings resets to false after the Reset has occured');
                }
            );

            view.querySelector('#playCountDivider').addEventListener('input',
                function () {
                    ApiClient.getPluginConfiguration(Helpers.pluginId).then(
                        function (config) {
                            const parsed = parseInt(view.querySelector('#playCountDivider').value);
                            const value = Number.isNaN(parsed) ? 1 : parsed;

                            config.systemSettings.playCountDivider = value;
                            ApiClient.updatePluginConfiguration(Helpers.pluginId, config);
                        }
                    );
                }
            );
            view.querySelector('#playCountDividerHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Play Count Divider',
                        `</div>When computing an initial time spent watching a video,<br>
                         the play count is often wrong (due to a pause/play cycle increasing the play count).<br>
                         The time spent watching a video is initially computed as Play Count * Runtime.<br
                         If a video was paused multiple times, and was in fact only watched once, the 4 or 5<br>
                         pauses will <b>increase the play count</b>.<br>
                         To remedy this, you can set the play count divider which changes the video's initial <br>
                         play time to (Play Count / Divider)*Runtime.  Play counts less than the divider are<br>
                         evaluated as 1.</div>
                         `, true);
                }
            );


            view.querySelector('#numMostActive').addEventListener('input',
                function () {
                    ApiClient.getPluginConfiguration(Helpers.pluginId).then(
                        function (config) {
                            const parsed = parseInt(view.querySelector('#numMostActive').value);
                            const value = Number.isNaN(parsed) ? 5 : parsed;

                            config.systemSettings.numMostActiveUsers = value;
                            ApiClient.updatePluginConfiguration(Helpers.pluginId, config);
                        }
                    );
                }
            );
            view.querySelector('#numMostActiveHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Number of Most Active Users', 'The default is 5, but you can limit how many most active users that are reported');
                }
            );

            view.querySelector('#showUnknownDVProfiles').addEventListener('click',
                function () {
                    ApiClient.getPluginConfiguration(Helpers.pluginId).then(
                        function (config) {
                            config.systemSettings.showUnknownDVProfiles = view.querySelector('#showUnknownDVProfiles').checked;
                            ApiClient.updatePluginConfiguration(Helpers.pluginId, config);
                        }
                    );
                }
            );

            view.querySelector('#showUnknownDVProfilesHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Show Unknown Dolby Vision Profile Count', 'Normally unknown Dolby Vision Profiles are hidden, checking this option will display the count of unknown Dolby Vision profiles.');
                }
            );

            view.querySelector('#showAllResolutions').addEventListener('click',
                function () {
                    ApiClient.getPluginConfiguration(Helpers.pluginId).then(
                        function (config) {
                            config.systemSettings.showAllResolutions = view.querySelector('#showAllResolutions').checked;
                            ApiClient.updatePluginConfiguration(Helpers.pluginId, config);
                        }
                    );
                }
            );
            view.querySelector('#showAllResolutionsHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Show All Resolutions', 'Normally only resolutions in use are show, checking this option will display all resolutions.');
                }
            );
        };
    }
);

