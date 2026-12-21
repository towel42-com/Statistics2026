define([
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_StatisticsTable.js' })
], function (StatisticsTable) {
    'use strict';

    /**
     * Maps a numeric completion percentage to a corresponding progress CSS class.
     * @param {number} value - Completion percentage (0 to 100).
     * @returns {string} CSS class name for the progress tier, or an empty string when zero.
     */
    function calculateProgressClass(value) {
        value = Math.round(value);
        if (value == 0)
            return ``;
        else if (value < 20)
            return `progress-red`;
        else if (value < 40)
            return `progress-darkRed`;
        else if (value < 60)
            return `progress-orange`;
        else if (value < 80)
            return `progress-darkOrange`;
        else if (value < 100)
            return `progress-darkGreen`;
        else
            return `progress-green`;
    }

    /**
     * Standalone TV series progress widget built on `StatisticsTable`.
     */
    class TVProgress {
        /**
         * @param {HTMLElement|Document} view - Root view container element.
         */
        constructor(view) {
            this.view = view;
            /** @type {any} */
            this.table = null;
        }

        /**
         * Builds the Tabulator column definitions for the TV series progress table.
         * @returns {Array<Record<string, any>>} Array of Tabulator column configuration objects.
         */
        static getColumns() {
            return [
                {
                    title: 'TV Series (Premiere Year)',
                    field: 'Name',
                    sorter: 'string',
                    hozAlign: 'left',
                    headerSort: true,
                    variableHeight: false,
                    headerFilter: 'input',
                    headerFilterPlaceholder: 'Filter series...',
                    /**
                     * @param {Event} e
                     * @param {any} cell
                     * @returns {string}
                     */
                    tooltip: function (e, cell) {
                        const info = cell.getRow().getData();
                        return `${info.Name} (${info.PremiereYear})`;
                    },
                    /**
                     * @param {any} cell
                     * @returns {HTMLElement}
                     */
                    formatter: function (cell) {
                        const item = cell.getRow().getData();
                        const yearString = (item.PremiereYear && item.PremiereYear > 0)
                            ? `(${item.PremiereYear})`
                            : '';

                        const wrapper = document.createElement('span');
                        wrapper.style.fontWeight = '500';
                        wrapper.innerHTML = `${item.Name} <span style="opacity: 0.6; font-size: 0.9em; margin-left: 4px;">${yearString}</span>`;
                        return wrapper;
                    }
                },
                {
                    title: 'Progress <span class="infoBlock" id="episodesInfo" style="margin-left: 6px; cursor: pointer;"><i class="md-icon">info</i></span>',
                    field: 'EpisodeProgess',
                    sorter: 'number',
                    hozAlign: 'left',
                    headerSort: true,
                    variableHeight: false,
                    /**
                     * @param {Event} e
                     * @param {any} cell
                     * @returns {string}
                     */
                    tooltip: function (e, cell) {
                        const info = cell.getRow().getData();
                        return info.Episodes ? info.Episodes.String : '';
                    },
                    /**
                     * @param {any} cell
                     * @returns {string}
                     */
                    formatter: function (cell) {
                        const info = cell.getRow().getData();
                        const el = cell.getElement();

                        if (el && info.Episodes && typeof info.Episodes.Percent === 'number') {
                            const progressClass = calculateProgressClass(info.Episodes.Percent);
                            if (progressClass) {
                                el.classList.add(progressClass);
                            }
                        }

                        return info.Episodes ? info.Episodes.String : '';
                    }
                },
                {
                    title: 'Score',
                    field: 'Score',
                    sorter: 'number',
                    hozAlign: 'left',
                    headerSort: true,
                    variableHeight: false,
                    /**
                     * @param {Event} e
                     * @param {any} cell
                     * @returns {string}
                     */
                    tooltip: function (e, cell) {
                        const info = cell.getRow().getData();
                        return `${info.ScoreStr}/10`;
                    },
                    /**
                     * @param {any} cell
                     * @returns {string}
                     */
                    formatter: function (cell) {
                        const info = cell.getRow().getData();
                        return `${info.ScoreStr}/10`;
                    }
                },
                {
                    title: 'Series Status',
                    field: 'Status',
                    sorter: 'string',
                    hozAlign: 'left',
                    headerSort: true,
                    variableHeight: false,
                    headerFilter: 'list',
                    headerFilterParams: {
                        values: {
                            '': 'All',
                            'Continuing': 'Continuing',
                            'Ended': 'Ended'
                        }
                    },
                    /**
                     * @param {Event} e
                     * @param {any} cell
                     * @returns {string}
                     */
                    tooltip: function (e, cell) {
                        return cell.getRow().getData().SeriesStatus || '';
                    },
                    /**
                     * @param {any} cell
                     * @returns {string}
                     */
                    formatter: function (cell) {
                        return cell.getRow().getData().SeriesStatus || '';
                    }
                }
            ];
        }

        /**
         * Initializes or reloads the TV series progress table for a given user.
         * @param {string} userName - Target user name for TV progress data.
         * @returns {void}
         */
        load(userName) {
            const titleEl = this.view.querySelector('#UserTitle');
            if (titleEl) {
                titleEl.innerHTML = 'TV Series Progress for: ' + userName;
            }

            const baseId = 'TVSeriesProgress';
            const endpoint = 'Statistics2026/tv_series_progress/' + encodeURIComponent(userName);

            const customOptions = {
                initialSort: [
                    { column: 'EpisodeProgess', dir: 'desc' }
                ]
            };

            if (this.table) {
                this.table.destroy();
                this.table = null;
            }

            this.table = new StatisticsTable(
                this.view,
                baseId,
                endpoint,
                TVProgress.getColumns(),
                null,
                customOptions
            );
        }

        /**
         * Destroys the active `StatisticsTable` instance if present.
         * @returns {void}
         */
        destroy() {
            if (this.table) {
                this.table.destroy();
                this.table = null;
            }
        }
    }

    return TVProgress;
});
