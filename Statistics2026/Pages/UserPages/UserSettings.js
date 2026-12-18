define([
    'baseView',
    'loading',
    'mainTabsManager',
    'toast',
    ApiClient.getUrl('Statistics2026/Asset', { file: 'Statistics2026_Pages_UserPages_UserHelpers.js' }),
    ApiClient.getUrl('Statistics2026/Asset', { file: 'Statistics2026_Pages_Helpers.js' }),
    ApiClient.getUrl('Statistics2026/Asset', { file: 'Statistics2026_Pages_SeriesFilter.js' }),
    ApiClient.getUrl('Statistics2026/Asset', { file: 'Statistics2026_Pages_CollectionFilter.js' }),
    'emby-input',
    'emby-button',
    'emby-checkbox',
    'emby-scroller',
    'emby-select'
],
    function (BaseView, loading, mainTabsManager, toast, UserPageHelpers, Helpers, SeriesFilter, CollectionFilter) {
        'use strict';

        /**
         * @param {HTMLElement | Element} view
         * @param {{ userId?: string } | Record<string, any> | null | undefined} params
         */
        function loadPage(view, params) {
            Helpers.getUserPluginConfig().then(
                function (config) {
                    const userId = params && params.userId;
                    if (userId) {
                        ApiClient.getUser(userId).then(function (/** @type {any} */ user) {
                            const titleEl = view.querySelector('#UserTitle');
                            if (titleEl && user) {
                                titleEl.innerHTML = 'Report Settings for: ' + (user.name || user.Name || '');
                            }
                        });
                    }

                    const reportSettings = (config && config.reportSettings) || {};

                    const showImagesEl = /** @type {HTMLInputElement | null} */ (view.querySelector('#showImages'));
                    if (showImagesEl) {
                        showImagesEl.checked = Boolean(reportSettings.showImages);
                    }

                    const numFavYearsEl = /** @type {HTMLInputElement | null} */ (view.querySelector('#numFavoriteYears'));
                    if (numFavYearsEl) {
                        numFavYearsEl.value = String(reportSettings.numFavoriteYears ?? '');
                    }

                    const numGenresEl = /** @type {HTMLInputElement | null} */ (view.querySelector('#numGenresToReport'));
                    if (numGenresEl) {
                        numGenresEl.value = String(reportSettings.numGenresToReport ?? '');
                    }

                    const numLastSeenEl = /** @type {HTMLInputElement | null} */ (view.querySelector('#numLastSeenToReport'));
                    if (numLastSeenEl) {
                        numLastSeenEl.value = String(reportSettings.numLastSeenToReport ?? '');
                    }

                    const numWatchedEl = /** @type {HTMLInputElement | null} */ (view.querySelector('#numWatchedToReport'));
                    if (numWatchedEl) {
                        numWatchedEl.value = String(reportSettings.numWatchedToReport ?? '');
                    }

                    const numTiedEl = /** @type {HTMLInputElement | null} */ (view.querySelector('#numTiedToReport'));
                    if (numTiedEl) {
                        numTiedEl.value = String(reportSettings.numTiedToReport ?? '');
                    }
                }
            );
        }

        /**
         * @param {(...args: any[]) => any} func
         * @param {number} delay
         */
        function debounce(func, delay) {
            /** @type {ReturnType<typeof setTimeout> | undefined} */
            let timeout;
            /**
             * @this {any}
             * @param {any[]} args
             */
            return function (...args) {
                if (timeout !== undefined) {
                    clearTimeout(timeout);
                }
                timeout = setTimeout(() => func.apply(this, args), delay);
            };
        }

        /**
         * @param {HTMLElement} view
         * @param {{ userId?: string } | Record<string, any> | null | undefined} params
         */
        return function (view, params) {
            /** @type {any} */
            let seriesFilterWidget = null;
            /** @type {any} */
            let collectionFilterWidget = null;

            view.addEventListener('viewshow', async function () {
                Helpers.initTabSystem(view, UserPageHelpers.getTabHierarchy, UserPageHelpers.getRelativeTabPageUrl);

                loadPage(view, params);

                if (!seriesFilterWidget) {
                    seriesFilterWidget = new SeriesFilter(view, '#seriesFilter', {
                        isGlobalFilter: false
                    });
                }
                seriesFilterWidget.load();

                if (!collectionFilterWidget) {
                    collectionFilterWidget = new CollectionFilter(view, '#collectionFilter', {
                        isGlobalFilter: false
                    });
                }
                collectionFilterWidget.load();
            });

            view.addEventListener('viewhide', function () {

            });

            view.addEventListener('viewdestroy', function () {
                if (seriesFilterWidget) {
                    seriesFilterWidget.destroy();
                    seriesFilterWidget = null;
                }
                if (collectionFilterWidget) {
                    collectionFilterWidget.destroy();
                    collectionFilterWidget = null;
                }
            });

            /**
             * @param {string} inputId
             * @param {string} settingKey
             */
            function bindNumericSetting(inputId, settingKey) {
                const inputEl = /** @type {HTMLInputElement | null} */ (view.querySelector('#' + inputId));
                if (!inputEl) {
                    return;
                }

                inputEl.addEventListener('input', function () {
                    Helpers.getUserPluginConfig().then(function (config) {
                        const parsed = parseInt(inputEl.value, 10);
                        const value = Number.isNaN(parsed) ? 5 : parsed;

                        config.reportSettings = config.reportSettings || {};
                        config.reportSettings[settingKey] = value;
                        Helpers.updateUserPluginConfiguration(config);
                    });
                });
            }

            const showImagesEl = /** @type {HTMLInputElement | null} */ (view.querySelector('#showImages'));
            if (showImagesEl) {
                showImagesEl.addEventListener('click', function () {
                    Helpers.getUserPluginConfig().then(function (config) {
                        config.reportSettings = config.reportSettings || {};
                        config.reportSettings.showImages = showImagesEl.checked;
                        Helpers.updateUserPluginConfiguration(config);
                    });
                });
            }

            const showImagesHelpEl = view.querySelector('#showImagesHelp');
            if (showImagesHelpEl) {
                showImagesHelpEl.addEventListener('click', function () {
                    Helpers.showInfo('Show Images', 'In reports and summaries, show the images along with the titles');
                });
            }

            bindNumericSetting('numFavoriteYears', 'numFavoriteYears');
            const numFavoriteYearsHelpEl = view.querySelector('#numFavoriteYearsHelp');
            if (numFavoriteYearsHelpEl) {
                numFavoriteYearsHelpEl.addEventListener('click', function () {
                    Helpers.showInfo('Number of Favorite Years', 'The default is 5, but when reporting a list of favorite years, how many should be shown?');
                });
            }

            bindNumericSetting('numGenresToReport', 'numGenresToReport');
            const numGenresToReportHelpEl = view.querySelector('#numGenresToReportHelp');
            if (numGenresToReportHelpEl) {
                numGenresToReportHelpEl.addEventListener('click', function () {
                    Helpers.showInfo('Number of Genres', 'The default is 5, but when reporting a list of genres, how many should be shown?');
                });
            }

            bindNumericSetting('numLastSeenToReport', 'numLastSeenToReport');
            const numLastSeenToReportHelpEl = view.querySelector('#numLastSeenToReportHelp');
            if (numLastSeenToReportHelpEl) {
                numLastSeenToReportHelpEl.addEventListener('click', function () {
                    Helpers.showInfo('Number of Last Seen', 'The default is 5, but when reporting a list of last seen videos, how many should be shown?');
                });
            }

            bindNumericSetting('numWatchedToReport', 'numWatchedToReport');
            const numWatchedToReportHelpEl = view.querySelector('#numWatchedToReportHelp');
            if (numWatchedToReportHelpEl) {
                numWatchedToReportHelpEl.addEventListener('click', function () {
                    Helpers.showInfo('Number of Most Watched', 'The default is 5, but when reporting a list of most watched videos, how many should be shown?');
                });
            }

            bindNumericSetting('numTiedToReport', 'numTiedToReport');
            const numTiedToReportHelpEl = view.querySelector('#numTiedToReportHelp');
            if (numTiedToReportHelpEl) {
                numTiedToReportHelpEl.addEventListener('click', function () {
                    Helpers.showInfo('Number of Tied Movies', 'The default is 5, but when reporting a list of movies, and the value is tied how many do you want to show?');
                });
            }
        };
    }
);
