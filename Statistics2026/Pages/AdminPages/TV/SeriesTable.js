define([
    'mainTabsManager',
    'appRouter',
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_AdminPages_AdminHelpers.js' }),
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_Helpers.js' }),
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_StatisticsTable.js' }),
    'emby-linkbutton'
],
    function (mainTabsManager, appRouter, AdminHelpers, Helpers, StatisticsTable) {
        'use strict';

        const baseId = 'series_results';
        const baseUrl = 'Statistics2026/series_table';
        const lastRunArray = ['MediaAnalysis', 'SeriesAnalysis'];
        let showStreaming = true;

        return function (view, params) {
            /** @type {any} */
            let table = null;

            view.addEventListener('viewshow', async function (e) {
                await Helpers.initTabSystem(view, AdminHelpers.getTabHierarchy);

                if (view.getAttribute('data-initialized') === 'true') {
                    return;
                }

                Helpers.getUserPluginConfig().then(function (config) {
                    Helpers.insertGetLastRunInfo(view, lastRunArray, 'lastRunInfo');
                    showStreaming = config.maxNumStreamingProviders != 0;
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
                const columns = [
                    {
                        title: 'Name',
                        field: 'DisplayName.SortBy',
                        sorter: 'string',
                        hozAlign: 'left',
                        headerSort: true,
                        variableHeight: false,
                        headerFilter: 'input',
                        headerFilterPlaceholder: 'Filter Series...',
                        tooltip: StatisticsTable.createTextTooltip('DisplayName'),
                        formatter: function (cell) {
                            const data = cell.getRow().getData();
                            return data.DisplayName ? data.DisplayName.Text : '';
                        }
                    },
                    {
                        title: 'Premiere Date',
                        field: 'PremiereDate',
                        sorter: 'date',
                        hozAlign: 'left',
                        headerSort: true,
                        variableHeight: false,
                        tooltip: StatisticsTable.createTextTooltip('PremiereDate'),
                        formatter: function (cell) {
                            return cell.getRow().getData().PremiereDate || '';
                        }
                    },
                    {
                        title: 'Episode Collection Progress',
                        field: 'CollectedInfoEp',
                        sorter: 'number',
                        hozAlign: 'left',
                        headerSort: true,
                        variableHeight: false,
                        tooltip: StatisticsTable.createTextTooltip('Extra'),
                        formatter: function (cell) {
                            return cell.getRow().getData().Extra || '';
                        }
                    },
                    {
                        title: 'Specials Collection Progress',
                        field: 'CollectedInfoSp',
                        sorter: 'number',
                        hozAlign: 'left',
                        headerSort: true,
                        variableHeight: false,
                        tooltip: StatisticsTable.createTextTooltip('Extra2'),
                        formatter: function (cell) {
                            return cell.getRow().getData().Extra2 || '';
                        }
                    }
                ];

                if (showStreaming) {
                    columns.push({
                        title: 'Streaming Provider(s)',
                        field: 'StreamingProviders',
                        sorter: 'string',
                        hozAlign: 'left',
                        headerSort: false,
                        variableHeight: true,
                        tooltip: StatisticsTable.createTextTooltip('StreamingProviders'),
                        formatter: function (cell) {
                            const data = cell.getRow().getData();
                            return StatisticsTable.formatHtmlWithImages(cell, data.StreamingProviders ? data.StreamingProviders.Text : '');
                        }
                    });
                }

                columns.push(
                    {
                        title: 'Location on Server',
                        field: 'ServerLocation.SortBy',
                        sorter: 'string',
                        hozAlign: 'left',
                        headerSort: true,
                        variableHeight: false,
                        headerFilter: 'input',
                        headerFilterPlaceholder: 'Filter location...',
                        tooltip: StatisticsTable.createTextTooltip('ServerLocation'),
                        formatter: function (cell) {
                            const data = cell.getRow().getData();
                            return data.ServerLocation ? data.ServerLocation.Text : '';
                        }
                    });

                return columns;
            }

            async function loadTableData() {
                const configValid = await Helpers.CheckForValidConfig();
                if (!configValid) {
                    view.querySelector(`#lastRunInfo`).style.display = 'none';
                    const statusEl = view.querySelector(`#${baseId}_status`);
                    if (statusEl) {
                        statusEl.style.display = 'none';
                    }
                    Dashboard.hideLoadingMsg();
                    return;
                }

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
