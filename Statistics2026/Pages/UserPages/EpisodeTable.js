define([
    'baseView',
    'loading',
    'mainTabsManager',
    ApiClient.getUrl('Statistics2026/Asset', { file: 'Statistics2026_Pages_UserPages_UserHelpers.js' }),
    ApiClient.getUrl('Statistics2026/Asset', { file: 'Statistics2026_Pages_Helpers.js' }),
    ApiClient.getUrl('Statistics2026/Asset', { file: 'Statistics2026_Pages_MediaStatusFilter.js' }),
    ApiClient.getUrl('Statistics2026/Asset', { file: 'Statistics2026_Pages_StatisticsTable.js' }),
    'emby-input',
    'emby-button',
    'emby-checkbox',
    'emby-scroller',
    'emby-select'
],
    function (BaseView, loading, mainTabsManager, UserPageHelpers, Helpers, MediaStatusFilter, StatisticsTable) {
        'use strict';

        const baseId = 'episode_results';
        const filterId = 'episodeDisplay';
        const baseUrl = 'Statistics2026/episode_table';
        const lastRunArray = ['MediaAnalysis', 'MissingEpisodesAnalysis', 'NotifyAvailableToday'];
        let showStreaming = true;

        return function (view, params) {
            /** @type {any} */
            let table = null;
            /** @type {any} */
            let mediaStatusFilterWidget = null;

            function ensureMediaStatusFilter() {
                if (!mediaStatusFilterWidget) {
                    mediaStatusFilterWidget = new MediaStatusFilter(view, '#mediaStatusFilter', {
                        baseId: baseId,
                        filterId: filterId,
                        mediaLabel: 'Episodes',
                        onChange: function () {
                            view.setAttribute('data-initialized', 'false');
                            loadTableData();
                        }
                    });
                }
                return mediaStatusFilterWidget;
            }

            view.addEventListener('viewshow', async function (event) {
                Helpers.initTabSystem(view, UserPageHelpers.getTabHierarchy, UserPageHelpers.getRelativeTabPageUrl);

                const statusFilter = ensureMediaStatusFilter();

                const configValid = await Helpers.CheckForValidConfig();
                if (!configValid) {
                    view.querySelector('#lastRunInfo').style.display = 'none';
                    loading.hide();
                    return;
                }

                if (view.getAttribute('data-initialized') === 'true') {
                    return; // Exit and prevent reload
                }

                Helpers.getUserPluginConfig().then(function (config) {
                    statusFilter.applyConfig(config);
                    Helpers.insertGetLastRunInfo(view, lastRunArray, 'lastRunInfo');
                    showStreaming = config.maxNumStreamingProviders != 0;
                    loadTableData();
                });
            });

            view.addEventListener('viewhide', function (event) {
            });

            view.addEventListener('viewdestroy', function (event) {
                if (table) {
                    table.destroy();
                    table = null;
                }
                if (mediaStatusFilterWidget) {
                    mediaStatusFilterWidget.destroy();
                    mediaStatusFilterWidget = null;
                }
            });

            function getTabulatorColumns() {
                const flags = ensureMediaStatusFilter().getFilterFlags();
                return StatisticsTable.getMediaColumns({
                    parentName: 'Series',
                    showOnServer: flags.showOnServer,
                    showMissing: flags.showMissing,
                    showStreaming: showStreaming,
                    isUserBasedTable: true,
                    showValidation: false,
                });
            }

            function getExtraQueryParams() {
                return ensureMediaStatusFilter().getExtraQueryParams();
            }

            async function loadTableData() {
                if (!table) {
                    table = new StatisticsTable(
                        view,
                        baseId,
                        baseUrl,
                        getTabulatorColumns(),
                        getExtraQueryParams
                    );
                } else {
                    table.setColumns(getTabulatorColumns());
                    table.setData();
                }

                view.setAttribute('data-initialized', 'true');
            }
        };
    }
);
