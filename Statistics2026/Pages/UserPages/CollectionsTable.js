define([
    'baseView',
    'loading',
    'mainTabsManager',
    ApiClient.getUrl('Statistics2026/Asset', { file: 'Pages/UserPages/UserHelpers.js' } ),
    ApiClient.getUrl('Statistics2026/Asset', { file: 'Statistics2026_Pages_Helpers.js' } ),
    ApiClient.getUrl('Statistics2026/Asset', { file: 'Statistics2026_Pages_StatisticsTable.js' } ),
    'emby-input',
    'emby-button',
    'emby-checkbox',
    'emby-scroller',
    'emby-select'
],
    function (BaseView, loading, mainTabsManager, UserPageHelpers, Helpers, StatisticsTable) {
        'use strict';

        const baseId = 'collection_results';
        const baseUrl = 'Statistics2026/collection_table';
        const lastRunArray = ['MediaAnalysis', 'CollectionAnalysis'];

        return function (view, params) {
            /** @type {any} */
            let table = null;

            view.addEventListener('viewshow', async function (e) {
                Helpers.initTabSystem(view, UserPageHelpers.getTabHierarchy, UserPageHelpers.getRelativeTabPageUrl);

                let configValid = await Helpers.CheckForValidConfig();
                if (!configValid) {
                    view.querySelector(`#lastRunInfo`).style.display = 'none';
                    loading.hide();
                    return;
                }

                if (view.getAttribute('data-initialized') === 'true') {
                    return; // Exit and prevent reload
                }

                Helpers.getUserPluginConfig().then(function (config) {
                    Helpers.insertGetLastRunInfo(view, lastRunArray, 'lastRunInfo');
                    loadTableData();
                });
            });

            view.addEventListener('viewhide', function (e) {
            });

            view.addEventListener('viewdestroy', function (e) {
                if (table) {
                    table.destroy();
                    table = null;
                }
            });

            function getTabulatorColumns() {
                return [
                    {
                        title: 'Name',
                        field: 'DisplayName.SortBy',
                        sorter: 'string',
                        hozAlign: 'left',
                        headerSort: true,
                        variableHeight: false,
                        headerFilter: 'input',
                        headerFilterPlaceholder: 'Filter Collection...',
                        tooltip: StatisticsTable.createTextTooltip('DisplayName'),
                        formatter: function (cell) {
                            const data = cell.getRow().getData();
                            return StatisticsTable.formatHtmlWithImages(cell, data.DisplayName ? data.DisplayName.Text : '');
                        }
                    },
                    {
                        title: 'Collection Progress',
                        field: 'CollectionProgress',
                        sorter: 'number',
                        hozAlign: 'left',
                        headerSort: true,
                        variableHeight: false,
                        tooltip: StatisticsTable.createTextTooltip('Extra'),
                        formatter: function (cell) {
                            const data = cell.getRow().getData();
                            return data.Extra ? data.Extra : '';
                        }
                    }
                ];
            }

            async function loadTableData() {
                if (!table) {
                    table = new StatisticsTable(
                        view,
                        baseId,
                        baseUrl,
                        getTabulatorColumns()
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
