define([
    'mainTabsManager',
    Dashboard.getConfigurationResourceUrl('Statistics2026_Pages_AdminPages_AdminHelpers.js'),
    Dashboard.getConfigurationResourceUrl('Statistics2026_Pages_Helpers.js')
],
    function (mainTabsManager, AdminHelpers, Helpers) {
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
                    view.querySelector('#excludeAdmin').checked = config.reportSettings.excludeAdmin;
                    view.querySelector('#hasConnectUserID').checked = config.reportSettings.hasConnectUserID;
                });

            Helpers.getUserPluginConfig().then(
                function (config) {
                    view.querySelector('#showImages').checked = config.reportSettings.showImages;

                    view.querySelector('#numFavoriteYears').value = config.reportSettings.numFavoriteYears;
                    view.querySelector('#numGenresToReport').value = config.reportSettings.numGenresToReport;
                    view.querySelector('#numLastSeenToReport').value = config.reportSettings.numLastSeenToReport;
                    view.querySelector('#numWatchedToReport').value = config.reportSettings.numWatchedToReport;
                    view.querySelector('#numTiedToReport').value = config.reportSettings.numTiedToReport;
                }
            );
        }

        return function (view, params) {
            // init code here
            view.addEventListener('viewshow', async function (e) {
                Helpers.initTabSystem(view, AdminHelpers.getTabHierarchy, Dashboard.getConfigurationPageUrl);

                loadPage(view, params);
            });

            view.addEventListener('viewhide', function (e) {

            });

            view.addEventListener('viewdestroy', function (e) {

            });

            view.querySelector('#excludeAdmin').addEventListener('click',
                function () {
                    ApiClient.getPluginConfiguration(Helpers.pluginId).then(
                        function (config) {
                            config.reportSettings.excludeAdmin = view.querySelector('#excludeAdmin').checked;
                            ApiClient.updatePluginConfiguration(Helpers.pluginId, config);
                        });
                }
            );
            view.querySelector('#excludeAdminHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Exclude Administrators', 'For security reasons, Administrators are not typically viewers of media and likely should be excluded from analysis.');
                });

            view.querySelector('#hasConnectUserID').addEventListener('click',
                function () {
                    ApiClient.getPluginConfiguration(Helpers.pluginId).then(
                        function (config) {
                            config.reportSettings.hasConnectUserID = view.querySelector('#hasConnectUserID').checked;
                            ApiClient.updatePluginConfiguration(Helpers.pluginId, config);
                        });
                }
            );
            view.querySelector('#hasConnectUserIDHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Show Users with Connect User ID', 'Normally all users are shown, checking this option will display only users with a Connect User ID.');
                });

            view.querySelector('#showImages').addEventListener('click',
                function () {
                    Helpers.getUserPluginConfig().then(function (config) {
                        config.reportSettings.showImages = view.querySelector('#showImages').checked;
                        Helpers.updateUserPluginConfiguration(config);
                    });
                }
            );
            view.querySelector('#showImagesHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Show Images', 'In reports and summaries, show the images along with the titles');
                });

            view.querySelector('#numFavoriteYears').addEventListener('input',
                function () {
                    Helpers.getUserPluginConfig().then(function (config) {
                        const parsed = parseInt(view.querySelector('#numFavoriteYears').value);
                        const value = Number.isNaN(parsed) ? 5 : parsed;

                        config.reportSettings.numFavoriteYears = value;
                        Helpers.updateUserPluginConfiguration(config);
                    });
                }
            );
            view.querySelector('#numFavoriteYearsHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Number of Favorite Years', 'The default is 5, but when reporting a list of favorite years, how many should be shown?');
                });

            view.querySelector('#numGenresToReport').addEventListener('input',
                function () {
                    Helpers.getUserPluginConfig().then(function (config) {
                        const parsed = parseInt(view.querySelector('#numGenresToReport').value);
                        const value = Number.isNaN(parsed) ? 5 : parsed;

                        config.reportSettings.numGenresToReport = value;
                        Helpers.updateUserPluginConfiguration(config);
                    });
                }
            );
            view.querySelector('#numGenresToReportHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Number of Genres', 'The default is 5, but when reporting a list of genres, how many should be shown?');
                });

            view.querySelector('#numLastSeenToReport').addEventListener('input',
                function () {
                    Helpers.getUserPluginConfig().then(function (config) {
                        const parsed = parseInt(view.querySelector('#numLastSeenToReport').value);
                        const value = Number.isNaN(parsed) ? 5 : parsed;

                        config.reportSettings.numLastSeenToReport = value;
                        Helpers.updateUserPluginConfiguration(config);
                    });
                }
            );
            view.querySelector('#numLastSeenToReportHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Number of Last Seen', 'The default is 5, but when reporting a list of last seen videos, how many should be shown?');
                });

            view.querySelector('#numWatchedToReport').addEventListener('input',
                function () {
                    Helpers.getUserPluginConfig().then(function (config) {
                        const parsed = parseInt(view.querySelector('#numWatchedToReport').value);
                        const value = Number.isNaN(parsed) ? 5 : parsed;

                        config.reportSettings.numWatchedToReport = value;
                        Helpers.updateUserPluginConfiguration(config);
                    });
                }
            );
            view.querySelector('#numWatchedToReportHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Number of Most Watched', 'The default is 5, but when reporting a list of most watched videos, how many should be shown?');
                });

            view.querySelector('#numTiedToReport').addEventListener('input',
                function () {
                    Helpers.getUserPluginConfig().then(function (config) {
                        const parsed = parseInt(view.querySelector('#numTiedToReport').value);
                        const value = Number.isNaN(parsed) ? 5 : parsed;

                        config.reportSettings.numTiedToReport = value;
                        Helpers.updateUserPluginConfiguration(config);
                    });
                }
            );
            view.querySelector('#numTiedToReportHelp').addEventListener('click',
                function () {
                    Helpers.showInfo('Number of Tied Movies', 'The default is 5, but when reporting a list of movies, and the value is tied how many do you want to show?');
                });
        };
    }
);

