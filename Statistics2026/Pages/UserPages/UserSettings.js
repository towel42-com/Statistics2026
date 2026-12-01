define([
    'baseView',
    'loading',
    'mainTabsManager',
    'toast',
    ApiClient.getUrl('web/configurationpage?name=Statistics2026_Pages_UserPages_UserHelpers.js'),
    ApiClient.getUrl('web/configurationpage?name=Statistics2026_Pages_Helpers.js'),
    ApiClient.getUrl('web/configurationpage?name=Statistics2026_Pages_SeriesFilter.js')
    'emby-input',
    'emby-button',
    'emby-checkbox',
    'emby-scroller',
    'emby-select'
],
    function (BaseView, loading, mainTabsManager, toast, UserPageHelpers, Helpers, SeriesFilter) {
        'use strict';

        function loadPage(view, params) {
            Helpers.getUserPluginConfig().then(
                function (config) {

                    ApiClient.getUser(params.userId).then(function (user) {
                        view.querySelector("#UserTitle").innerHTML = "Report Settings for: " + user.name;
                    });
                    view.querySelector("#showImages").checked = config.userReportSettings.showImages;

                    view.querySelector("#numFavoriteYears").value = config.userReportSettings.numFavoriteYears;
                    view.querySelector("#numGenresToReport").value = config.userReportSettings.numGenresToReport;
                    view.querySelector("#numLastSeenToReport").value = config.userReportSettings.numLastSeenToReport;
                    view.querySelector("#numWatchedToReport").value = config.userReportSettings.numWatchedToReport;
                    view.querySelector("#numTiedToReport").value = config.userReportSettings.numTiedToReport;

                    const collectionFilters = config.movieSettings.CollectionFiltersForMissingMovies || [];
                    view.querySelector("#collectionFilterList").value = collectionFilters.join('\n');
                }
            );
        }

        function debounce(func, delay) {
            let timeout;
            return function (...args) {
                clearTimeout(timeout);
                timeout = setTimeout(() => func.apply(this, args), delay);
            };
        }

        return function (view, params) {
            let seriesFilterWidget = null;

            view.addEventListener('viewshow', async function (e) {
                Helpers.initTabSystem(view, UserPageHelpers.getTabHierarchy, UserPageHelpers.getRelativeTabPageUrl);

                loadPage(view, params);

                if (!seriesFilterWidget) {
                    seriesFilterWidget = new SeriesFilter(view, '#seriesFilter');
                }
                seriesFilterWidget.load();
            });

            view.addEventListener('viewhide', function (e) {

            });

            view.addEventListener('viewdestroy', function (e) {
                if (seriesFilterWidget) {
                    seriesFilterWidget.destroy();
                    seriesFilterWidget = null;
                }
            });

            function saveConfigData() {
                loading.show();

                const collectionAutosaveStatus = view.querySelector('#collectionAutosaveStatus');
                collectionAutosaveStatus.textContent = "Saving...";
                collectionAutosaveStatus.style.color = "#ffb703";
                collectionAutosaveStatus.style.opacity = "1";

                const filterList = view.querySelector('#collectionFilterList');
                const missingMovieFilters = filterList.value
                    .split('\n')
                    .map(line => line.trim())
                    .filter(line => line.length > 0);

                return Helpers.getUserPluginConfig()
                    .then(function (config) {
                        config.movieSettings.CollectionFiltersForMissingMovies = missingMovieFilters;
                        return Helpers.updateUserPluginConfiguration(config);
                    })
                    .then(function (result) {
                        collectionAutosaveStatus.textContent = "Saved";
                        collectionAutosaveStatus.style.color = "#52b788";

                        setTimeout(() => {
                            collectionAutosaveStatus.style.opacity = "0";
                        }, 2000);

                        loading.hide();
                        toast('Settings saved');
                    })
                    .catch(function (err) {
                        collectionAutosaveStatus.textContent = "Error saving";
                        collectionAutosaveStatus.style.color = "#e63946";

                        loading.hide();
                        toast('Error saving settings');
                        console.error(err);
                    });
            }

            const debouncedSave = debounce(saveConfigData, 1000);
            view.querySelector('#collectionFilterList').addEventListener('blur', function () {
                saveConfigData();
            });

            view.querySelector('#collectionFilterList').addEventListener('input', function () {
                const autosaveStatus = view.querySelector('#collectionAutosaveStatus');
                autosaveStatus.textContent = "Unsaved Changes...";
                autosaveStatus.style.color = "#e63946";
                autosaveStatus.style.opacity = "1";

                debouncedSave();
            });

            view.querySelector("#collectionFilterHelp").addEventListener("click",
                function () {
                    Helpers.showInfo("Collection Filter", "Regular expressions or strings, that when matched remove the matches from the missing report.");
                });

            view.querySelector("#showImages").addEventListener("click",
                function () {
                    Helpers.getUserPluginConfig().then(function (config) {
                        config.userReportSettings.showImages = view.querySelector("#showImages").checked;
                        Helpers.updateUserPluginConfiguration(config);
                    });
                }
            );
            view.querySelector("#showImagesHelp").addEventListener("click",
                function () {
                    Helpers.showInfo("Show Images", "In reports and summaries, show the images along with the titles");
                });

            view.querySelector("#numFavoriteYears").addEventListener("input",
                function () {
                    Helpers.getUserPluginConfig().then(function (config) {
                        const parsed = parseInt(view.querySelector("#numFavoriteYears").value);
                        const value = Number.isNaN(parsed) ? 5 : parsed;

                        config.userReportSettings.numFavoriteYears = value;
                        Helpers.updateUserPluginConfiguration(config);
                    });
                }
            );
            view.querySelector("#numFavoriteYearsHelp").addEventListener("click",
                function () {
                    Helpers.showInfo("Number of Favorite Years", "The default is 5, but when reporting a list of favorite years, how many should be shown?");
                });

            view.querySelector("#numGenresToReport").addEventListener("input",
                function () {
                    Helpers.getUserPluginConfig().then(function (config) {
                        const parsed = parseInt(view.querySelector("#numGenresToReport").value);
                        const value = Number.isNaN(parsed) ? 5 : parsed;

                        config.userReportSettings.numGenresToReport = value;
                        Helpers.updateUserPluginConfiguration(config);
                    });
                }
            );
            view.querySelector("#numGenresToReportHelp").addEventListener("click",
                function () {
                    Helpers.showInfo("Number of Genres", "The default is 5, but when reporting a list of genres, how many should be shown?");
                });

            view.querySelector("#numLastSeenToReport").addEventListener("input",
                function () {
                    Helpers.getUserPluginConfig().then(function (config) {
                        const parsed = parseInt(view.querySelector("#numLastSeenToReport").value);
                        const value = Number.isNaN(parsed) ? 5 : parsed;

                        config.userReportSettings.numLastSeenToReport = value;
                        Helpers.updateUserPluginConfiguration(config);
                    });
                }
            );
            view.querySelector("#numLastSeenToReportHelp").addEventListener("click",
                function () {
                    Helpers.showInfo("Number of Last Seen", "The default is 5, but when reporting a list of last seen videos, how many should be shown?");
                });

            view.querySelector("#numWatchedToReport").addEventListener("input",
                function () {
                    Helpers.getUserPluginConfig().then(function (config) {
                        const parsed = parseInt(view.querySelector("#numWatchedToReport").value);
                        const value = Number.isNaN(parsed) ? 5 : parsed;

                        config.userReportSettings.numWatchedToReport = value;
                        Helpers.updateUserPluginConfiguration(config);
                    });
                }
            );
            view.querySelector("#numWatchedToReportHelp").addEventListener("click",
                function () {
                    Helpers.showInfo("Number of Most Watched", "The default is 5, but when reporting a list of most watched videos, how many should be shown?");
                });

            view.querySelector("#numTiedToReport").addEventListener("input",
                function () {
                    Helpers.getUserPluginConfig().then(function (config) {
                        const parsed = parseInt(view.querySelector("#numTiedToReport").value);
                        const value = Number.isNaN(parsed) ? 5 : parsed;

                        config.userReportSettings.numTiedToReport = value;
                        Helpers.updateUserPluginConfiguration(config);
                    });
                }
            );
            view.querySelector("#numTiedToReportHelp").addEventListener("click",
                function () {
                    Helpers.showInfo("Number of Tied Movies", "The default is 5, but when reporting a list of movies, and the value is tied how many do you want to show?");
                });
        };
    }
);

