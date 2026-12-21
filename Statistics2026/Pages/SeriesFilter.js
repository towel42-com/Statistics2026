define([
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_Helpers.js' }),
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_StatisticsTable.js' }),
    'toast',
    'emby-checkbox',
    'emby-input'
], function (Helpers, StatisticsTable, toast) {
    'use strict';

    class SeriesFilter {
        /**
         * @param {HTMLElement | Element} view
         * @param {string | HTMLElement | Element | null} container
         * @param {{
         *   isGlobalFilter?: boolean,
         *   systemDefaultsLabel?: string,
         *   useSystemDefaults?: boolean,
         *   onSystemDefaultsChanged?: ((useDefaults: boolean) => void) | null,
         *   baseId?: string,
         *   loadUrl?: string,
         *   globalLoadUrl?: string,
         *   saveUrl?: string,
         *   globalSaveUrl?: string,
         *   title?: string,
         *   description?: string,
         *   tableOptions?: Record<string, any>
         * }} [options]
         */
        constructor(view, container, options = {}) {
            this.view = view;
            this.container = /** @type {HTMLElement | null} */ (
                typeof container === 'string'
                    ? this.view.querySelector(container)
                    : container
            );

            if (!this.container) {
                throw new Error('SeriesFilter: Container element not found.');
            }

            /**
             * @type {{
             *   isGlobalFilter: boolean,
             *   systemDefaultsLabel: string,
             *   useSystemDefaults: boolean,
             *   onSystemDefaultsChanged: ((useDefaults: boolean) => void) | null,
             *   baseId: string,
             *   loadUrl: string,
             *   globalLoadUrl: string,
             *   saveUrl: string,
             *   globalSaveUrl: string,
             *   title: string,
             *   description: string,
             *   tableOptions: Record<string, any>
             * }}
             */
            this.options = Object.assign({
                isGlobalFilter: true,
                systemDefaultsLabel: 'Use system defaults',
                useSystemDefaults: false,
                onSystemDefaultsChanged: /** @type {((useDefaults: boolean) => void) | null} */ (null),
                baseId: 'seriesFilter',
                loadUrl: 'Statistics2026/series_filters',
                globalLoadUrl: 'Statistics2026/default_series_filters',
                saveUrl: 'Statistics2026/set_series_filter',
                globalSaveUrl: 'Statistics2026/set_default_series_filter',
                title: 'Missing Series Filter',
                description: 'Set the seasons to track missing episodes.  Uncheck to no longer track.  Set the minimum and/or maximum season to track.',
                tableOptions: {
                    showFooter: false,
                    paginationSize: 25,
                    paginationSizeSelector: [5, 10, 25, 50, 100, 250],
                    paginationCounter: 'rows',
                    maxHeight: '380px'
                }
            }, options);

            this.useSystemDefaults = !!this.options.useSystemDefaults;
            /** @type {any} */
            this.table = null;
            /** @type {HTMLInputElement | null} */
            this.systemDefaultsCheckbox = null;
            /** @type {HTMLElement | null} */
            this.bodyEl = null;

            this.onItemChanged = this.onItemChanged.bind(this);
            this.handleSystemDefaultsChange = this.handleSystemDefaultsChange.bind(this);

            this.render();
            this.cacheElements();
            this.bindEvents();
            this.updateDisabledState();
        }

        render() {
            if (!this.container) {
                return;
            }

            const systemDefaultsHtml = !!this.options.isGlobalFilter ? ''
                : `
                    <div class="checkboxContainer checkboxContainer-withDescription" style="margin-top: 2em; margin-bottom: 0.5em;">
                        <label class="emby-checkbox-label">
                            <input is="emby-checkbox" type="checkbox" class="seriesfilter-systemdefaults" ${this.useSystemDefaults ? 'checked' : ''} />
                            <span>${this.options.systemDefaultsLabel}</span>
                        </label>
                    </div>
                `;

            this.container.innerHTML = `
                ${systemDefaultsHtml}
                <div class="inputContainer seriesfilter-body">
                    <div class="sectionTitle" style="margin-top: ${this.options.isGlobalFilter ? '2em' : '0.5em'}; margin-bottom: 2em;"><b>${this.options.title}</b></div>
                    <p class="fieldDescription" style="margin-top: 0; margin-bottom: 1.5em;">
                        ${this.options.description}
                    </p>

                    <div id="${this.options.baseId}_table" style="width:95%; margin-bottom: 100px;"></div>
                </div>
            `;
        }

        cacheElements() {
            if (!this.container) {
                return;
            }

            this.systemDefaultsCheckbox = /** @type {HTMLInputElement | null} */ (
                this.container.querySelector('.seriesfilter-systemdefaults')
            );
            this.bodyEl = /** @type {HTMLElement | null} */ (
                this.container.querySelector('.seriesfilter-body')
            );
        }

        bindEvents() {
            if (this.systemDefaultsCheckbox) {
                this.systemDefaultsCheckbox.addEventListener('change', this.handleSystemDefaultsChange);
            }
        }

        /**
         * @param {any} value
         */
        setUseSystemDefaults(value) {
            this.useSystemDefaults = !!value;
            if (this.systemDefaultsCheckbox) {
                this.systemDefaultsCheckbox.checked = this.useSystemDefaults;
            }
            this.updateDisabledState();
        }

        updateDisabledState() {
            const isDisabled = !this.options.isGlobalFilter && this.useSystemDefaults;

            if (this.bodyEl) {
                this.bodyEl.style.opacity = isDisabled ? '0.5' : '1';
                this.bodyEl.style.pointerEvents = isDisabled ? 'none' : '';

                const controls = /** @type {NodeListOf<HTMLInputElement | HTMLSelectElement | HTMLButtonElement>} */ (
                    this.bodyEl.querySelectorAll('input, select, button')
                );
                for (let ii = 0; ii < controls.length; ii++) {
                    const control = controls[ii];
                    if (control) {
                        control.disabled = isDisabled;
                    }
                }
            }
        }

        handleSystemDefaultsChange() {
            const checked = !!(this.systemDefaultsCheckbox && this.systemDefaultsCheckbox.checked);
            this.setUseSystemDefaults(checked);

            const onSystemDefaultsChanged = this.options.onSystemDefaultsChanged;
            if (typeof onSystemDefaultsChanged === 'function') {
                onSystemDefaultsChanged(this.useSystemDefaults);
            }

            Helpers.getUserPluginConfig().then(async (config) => {
                config.reportSettings = config.reportSettings || {};
                config.reportSettings.useServerSeriesFilterDefaults = this.useSystemDefaults;
                await Helpers.updateUserPluginConfiguration(config);
                this.load();
            }).then(() => {
                toast('Settings saved');
            }).catch((error) => {
                console.error('Failed to save system defaults setting:', error);
                toast('Failed to save settings');
            });
        }

        /**
         * @param {Record<string, any>} filterItem
         */
        saveSeriesFilterItem(filterItem) {
            const baseUrl = ApiClient.getUrl(this.options.isGlobalFilter ? this.options.globalSaveUrl : this.options.saveUrl);

            /** @type {Record<string, string>} */
            const params = {
                series_id: String(filterItem.SeriesId || ''),
                track_series: String(!!filterItem.TrackSeries),
                track_specials: String(!!filterItem.TrackSpecials),
                min_season: String(filterItem.MinSeason !== null && filterItem.MinSeason !== undefined ? filterItem.MinSeason : -1),
                max_season: String(filterItem.MaxSeason !== null && filterItem.MaxSeason !== undefined ? filterItem.MaxSeason : -1),
            };

            const queryString = new URLSearchParams(params).toString();
            const finalUrl = `${baseUrl}?${queryString}`;

            ApiClient.ajax({
                type: 'POST',
                url: finalUrl,
                dataType: 'text'
            }).then(function () {
                console.log(`Successfully updated configuration for Series ID: ${filterItem.SeriesId}`);
                toast('Settings saved');
            }).catch(function (error) {
                console.error('Plugin endpoint failed:', error);
                toast('Failed to save settings');
            });
        }

        getSeriesFilterTabulatorColumns() {
            const onItemChanged = this.onItemChanged;
            const isDisabled = () => !this.options.isGlobalFilter && this.useSystemDefaults;

            return [
                {
                    title: 'Series Name (Year)',
                    field: 'SeriesName',
                    sorter: 'string',
                    hozAlign: 'left',
                    headerSort: true,
                    variableHeight: true,
                    vertAlign: 'middle',
                    headerFilter: 'input',
                    headerFilterPlaceholder: 'Filter Series...',
                    /**
                     * @param {Event} e
                     * @param {any} cell
                     * @returns {string}
                     */
                    tooltip: function (e, cell) {
                        const item = cell.getRow().getData();
                        return item.PremiereYear && item.PremiereYear > 0
                            ? `${item.Name} (${item.PremiereYear})`
                            : item.Name;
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
                    title: 'Track Series?',
                    field: 'TrackSeries',
                    sorter: 'boolean',
                    hozAlign: 'left',
                    headerSort: true,
                    variableHeight: true,
                    vertAlign: 'middle',
                    headerFilter: 'list',
                    headerFilterParams: { values: { '': 'All', '1': 'Yes', '0': 'No' } },
                    /**
                     * @param {any} cell
                     * @returns {HTMLElement}
                     */
                    formatter: function (cell) {
                        const item = cell.getRow().getData();
                        const label = document.createElement('label');
                        label.className = 'emby-checkbox-label';
                        label.innerHTML = `
                            <input is="emby-checkbox" type="checkbox" class="seriesfilter-trackseries" ${item.TrackSeries ? 'checked' : ''} ${isDisabled() ? 'disabled' : ''} />
                            <span class="checkboxLabel">${item.TrackSeries ? 'Yes' : 'No'}</span>
                        `;

                        const checkbox = /** @type {HTMLInputElement | null} */ (label.querySelector('input'));
                        const textSpan = /** @type {HTMLElement | null} */ (label.querySelector('.checkboxLabel'));

                        if (checkbox) {
                            checkbox.addEventListener('change', function () {
                                item.TrackSeries = checkbox.checked;
                                if (textSpan) {
                                    textSpan.textContent = item.TrackSeries ? 'Yes' : 'No';
                                }
                                onItemChanged(item, 'TrackSeries');
                            });
                        }

                        return label;
                    }
                },
                {
                    title: 'Track Specials?',
                    field: 'TrackSpecials',
                    sorter: 'boolean',
                    hozAlign: 'left',
                    headerSort: true,
                    variableHeight: true,
                    vertAlign: 'middle',
                    headerFilter: 'list',
                    headerFilterParams: { values: { '': 'All', '1': 'Yes', '0': 'No' } },
                    /**
                     * @param {any} cell
                     * @returns {HTMLElement}
                     */
                    formatter: function (cell) {
                        const item = cell.getRow().getData();
                        const label = document.createElement('label');
                        label.className = 'emby-checkbox-label';
                        label.innerHTML = `
                            <input is="emby-checkbox" type="checkbox" class="seriesfilter-trackspecials" ${item.TrackSpecials ? 'checked' : ''} ${isDisabled() ? 'disabled' : ''} />
                            <span class="checkboxLabel">${item.TrackSpecials ? 'Yes' : 'No'}</span>
                        `;

                        const checkbox = /** @type {HTMLInputElement | null} */ (label.querySelector('input'));
                        const textSpan = /** @type {HTMLElement | null} */ (label.querySelector('.checkboxLabel'));

                        if (checkbox) {
                            checkbox.addEventListener('change', function () {
                                item.TrackSpecials = checkbox.checked;
                                if (textSpan) {
                                    textSpan.textContent = item.TrackSpecials ? 'Yes' : 'No';
                                }
                                onItemChanged(item, 'TrackSpecials');
                            });
                        }

                        return label;
                    }
                },
                {
                    title: 'Min Season Number',
                    field: 'MinSeason',
                    headerSort: false,
                    hozAlign: 'left',
                    vertAlign: 'middle',
                    /**
                     * @param {any} cell
                     * @returns {HTMLElement}
                     */
                    formatter: function (cell) {
                        const item = cell.getRow().getData();
                        const maxAttr = item.NumSeasons ? `max="${item.NumSeasons}"` : '';
                        const valAttr = (item.MinSeason !== undefined && item.MinSeason !== -1) ? `value="${item.MinSeason}"` : '';

                        const wrapper = document.createElement('div');
                        wrapper.style.width = '100%';
                        wrapper.innerHTML = `<input is="emby-input" type="number" class="seriesfilter-minseason" min="1" ${maxAttr} ${valAttr} ${isDisabled() ? 'disabled' : ''} style="width: 100%; margin: 0;" placeholder="Min Season" />`;

                        const input = /** @type {HTMLInputElement | null} */ (wrapper.querySelector('input'));
                        if (input) {
                            input.addEventListener('change', function () {
                                const parsed = parseInt(input.value, 10);
                                item.MinSeason = isNaN(parsed) ? -1 : parsed;
                                onItemChanged(item, 'MinSeason');
                            });
                        }

                        return wrapper;
                    }
                },
                {
                    title: 'Max Season Number',
                    field: 'MaxSeason',
                    headerSort: false,
                    hozAlign: 'left',
                    vertAlign: 'middle',
                    /**
                     * @param {any} cell
                     * @returns {HTMLElement}
                     */
                    formatter: function (cell) {
                        const item = cell.getRow().getData();
                        const maxAttr = item.NumSeasons ? `max="${item.NumSeasons}"` : '';
                        const valAttr = (item.MaxSeason !== undefined && item.MaxSeason !== -1) ? `value="${item.MaxSeason}"` : '';

                        const wrapper = document.createElement('div');
                        wrapper.style.width = '100%';
                        wrapper.innerHTML = `<input is="emby-input" type="number" class="seriesfilter-maxseason" min="1" ${maxAttr} ${valAttr} ${isDisabled() ? 'disabled' : ''} style="width: 100%; margin: 0;" placeholder="Max Season" />`;

                        const input = /** @type {HTMLInputElement | null} */ (wrapper.querySelector('input'));
                        if (input) {
                            input.addEventListener('change', function () {
                                const parsed = parseInt(input.value, 10);
                                item.MaxSeason = isNaN(parsed) ? -1 : parsed;
                                onItemChanged(item, 'MaxSeason');
                            });
                        }

                        return wrapper;
                    }
                }
            ];
        }

        /**
         * @param {Record<string, any>} item
         * @param {string} fieldName
         */
        onItemChanged(item, fieldName) {
            this.saveSeriesFilterItem(item);
        }

        load() {
            const loadTable = () => {
                const columns = this.getSeriesFilterTabulatorColumns();

                if (!this.table) {
                    this.table = new StatisticsTable(
                        this.view,
                        this.options.baseId,
                        this.options.isGlobalFilter ? this.options.globalLoadUrl : this.options.loadUrl,
                        columns,
                        null,
                        this.options.tableOptions
                    );
                } else {
                    this.table.setColumns(columns);
                    this.table.setData();
                }

                this.updateDisabledState();
            };

            if (!this.options.isGlobalFilter) {
                Helpers.getUserPluginConfig().then((config) => {
                    const reportSettings = (config && config.reportSettings) || {};
                    this.setUseSystemDefaults(!!reportSettings.useServerSeriesFilterDefaults);
                    loadTable();
                }).catch(() => {
                    loadTable();
                });
            } else {
                loadTable();
            }
        }

        destroy() {
            if (this.systemDefaultsCheckbox) {
                this.systemDefaultsCheckbox.removeEventListener('change', this.handleSystemDefaultsChange);
            }
            if (this.table) {
                this.table.destroy();
                this.table = null;
            }
            if (this.container) {
                this.container.innerHTML = '';
            }
        }
    }

    return SeriesFilter;
});
