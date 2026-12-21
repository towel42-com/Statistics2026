define([
    'mainTabsManager',
    'appRouter',
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_AdminPages_AdminHelpers.js' }),
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_Helpers.js' }),
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_MediaStatusFilter.js' }),
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_StatisticsTable.js' }),
    'emby-linkbutton'
],
    function (mainTabsManager, appRouter, AdminHelpers, Helpers, MediaStatusFilter, StatisticsTable) {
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
                        isSystemDefault: true,
                        onChange: function () {
                            view.setAttribute('data-initialized', 'false');
                            loadTableData();
                        }
                    });
                }
                return mediaStatusFilterWidget;
            }

            view.addEventListener('viewshow', async function (event) {
                await Helpers.initTabSystem(view, AdminHelpers.getTabHierarchy);

                const statusFilter = ensureMediaStatusFilter();

                if (view.getAttribute('data-initialized') === 'true') {
                    return;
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

            async function getTabulatorColumns() {
                const flags = ensureMediaStatusFilter().getFilterFlags();
                const debugEnabled = await Helpers.showDebugInfo();
                return StatisticsTable.getMediaColumns({
                    parentName: 'Series',
                    showOnServer: flags.showOnServer,
                    showMissing: flags.showMissing,
                    showStreaming: showStreaming,
                    isUserBasedTable: false,
                    showValidation: debugEnabled
                });
            }

            function getExtraQueryParams() {
                return ensureMediaStatusFilter().getExtraQueryParams();
            }

            async function loadTableData() {
                const configValid = await Helpers.CheckForValidConfig();
                if (!configValid) {
                    view.querySelector('#lastRunInfo').style.display = 'none';
                    const statusEl = view.querySelector(`#${baseId}_status`);
                    if (statusEl) {
                        statusEl.style.display = 'none';
                    }
                    Dashboard.hideLoadingMsg();
                    return;
                }

                const columns = await getTabulatorColumns();
                if (!table) {
                    table = new StatisticsTable(
                        view,
                        baseId,
                        baseUrl,
                        columns,
                        getExtraQueryParams
                    );
                } else {
                    table.setColumns(columns);
                    table.setData();
                }

                view.setAttribute('data-initialized', 'true');
            }
        };
    }
);
