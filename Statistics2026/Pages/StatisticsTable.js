define([
    ApiClient.getUrl('web/configurationpage?name=Statistics2026_tabulator_tabulator.js')
], function (Tabulator) {
    'use strict';

    /**
     * Injects the Tabulator CSS stylesheet into `document.head` if not already present.
     * @returns {void}
     */
    (function injectTabulatorStyleSheet() {
        const cssId = 'statistics2026-tabulator-stylesheet';
        if (!document.getElementById(cssId)) {
            const link = document.createElement('link');
            link.id = cssId;
            link.rel = 'stylesheet';
            link.type = 'text/css';
            link.href = ApiClient.getUrl('web/configurationpage', {
                name: 'Statistics2026_tabulator_tabulator.css',
                v: '2'
            });
            document.head.appendChild(link);
        }
    })();

    /**
     * IntersectionObserver that resolves authenticated image URLs and swaps `data-src` into `src` lazily.
     * @type {IntersectionObserver}
     */
    const lazyImageObserver = new IntersectionObserver(function (entries, observer) {
        entries.forEach(function (entry) {
            if (entry.isIntersecting) {
                const img = /** @type {HTMLImageElement} */ (entry.target);
                const dataSrc = img.getAttribute("data-src");
                if (dataSrc) {
                    /** @type {string} */
                    let resolvedSrc = dataSrc;
                    if (!/^(https?:|data:)/i.test(resolvedSrc)) {
                        const apiUrl = resolvedSrc.startsWith("/")
                            ? resolvedSrc
                            : ApiClient.getUrl(resolvedSrc);
                        resolvedSrc = String(apiUrl || resolvedSrc);
                        const token = ApiClient.accessToken();
                        if (token && !/[?&]api_key=/i.test(resolvedSrc)) {
                            resolvedSrc += (resolvedSrc.includes("?") ? "&" : "?") + "api_key=" + encodeURIComponent(token);
                        }
                    }

                    img.src = resolvedSrc;
                    img.removeAttribute("data-src");
                    img.classList.remove("lazy");
                }
                observer.unobserve(img);
            }
        });
    }, {
        rootMargin: "100px 0px"
    });

    /**
     * Fetches the current user's Statistics2026 plugin configuration from the server.
     * @async
     * @returns {Promise<Record<string, any>>}
     */
    async function fetchUserPluginConfig() {
        const url = ApiClient.getUrl('/emby/Statistics2026/get_user_config');
        return await ApiClient.getJSON(url);
    }

    /**
     * Persists updated user plugin configuration settings to the server.
     * @async
     * @param {Record<string, any>} config
     * @returns {Promise<*>}
     */
    async function persistUserPluginConfig(config) {
        const url = ApiClient.getUrl('/emby/Statistics2026/set_user_config');
        return await ApiClient.ajax({
            type: 'POST',
            url: url,
            data: JSON.stringify(config),
            contentType: 'application/json'
        });
    }

    /**
     * Maps a numeric completion percentage to a corresponding progress CSS class.
     * @param {number} value
     * @returns {string}
     */
    function calculateProgressClass(value) {
        value = Math.round(value);
        if (value === 0) return '';
        if (value < 20) return 'progress-red';
        if (value < 40) return 'progress-darkRed';
        if (value < 60) return 'progress-orange';
        if (value < 80) return 'progress-darkOrange';
        if (value < 100) return 'progress-darkGreen';
        return 'progress-green';
    }

    /**
     * Calculates the rounded number of calendar days elapsed from a given date to today.
     * @param {Date} date
     * @returns {number}
     */
    function numDaysTo(date) {
        const todayDT = new Date();
        const today = new Date(todayDT.getFullYear(), todayDT.getMonth(), todayDT.getDate());
        const numMS = today.getTime() - date.getTime();
        const msPerDay = 24 * 60 * 60 * 1000;
        return Math.round(numMS / msPerDay);
    }

    /**
     * Maps the age of a media item's date to a status CSS class based on elapsed days.
     * @param {Date} date
     * @returns {string}
     */
    function calculateMediaStatusClass(date) {
        const numDays = numDaysTo(date);
        if (numDays < 0) return '';
        if (numDays <= 3) return 'progress-green';
        if (numDays < 7) return 'progress-darkGreen';
        if (numDays < 14) return 'progress-yellow';
        if (numDays < 28) return 'progress-orange';
        if (numDays < 42) return 'progress-darkOrange';
        if (numDays < 56) return 'progress-red';
        return 'progress-darkRed';
    }

    /**
     * Standalone wrapper class for remote-paginated, remote-sorted, remote-filtered
     * Tabulator grids in the Statistics2026 Emby plugin.
     */
    class StatisticsTable {
        /**
         * @param {HTMLElement|Document} view - Root view container element.
         * @param {string} baseId - Prefix ID used to locate `#${baseId}_table` and persist table state.
         * @param {string} endpoint - Backend API endpoint path queried for table rows.
         * @param {Array<Record<string, any>>} columns - Tabulator column definition objects.
         * @param {((reqParams: any) => Record<string, any>) | null} [getExtraParamsFn=null] - Optional callback adding extra query parameters.
         * @param {Record<string, any>} [customOptions={}] - Optional Tabulator options overriding defaults (supports `showFooter`, defaulting to `true`).
         */
        constructor(view, baseId, endpoint, columns, getExtraParamsFn = null, customOptions = {}) {
            this.view = view;
            this.baseId = baseId;
            this.endpoint = endpoint;
            this.columns = columns;
            this.getExtraParamsFn = getExtraParamsFn;
            this.customOptions = customOptions || {};

            const selector = `#${baseId}_table`;
            /** @type {HTMLElement | null} */
            this.container = view.querySelector(selector);
            /** @type {any} */
            this.table = null;

            this._isInitialLoad = true;
            this._isTableBuilt = false;
            this._isApplyingSavedState = false;
            /** @type {Array<string> | null} */
            this._pendingColumnOrder = null;
            /** @type {{paginationSize?: number, initialSort?: Array<{column: string, dir: 'asc'|'desc'}>, columnOrder?: Array<string>} | null} */
            this._pendingSavedState = null;

            /** @type {MutationObserver | null} */
            this._footerObserver = null;
            /** @type {(() => void) | null} */
            this._topScrollResizeHandler = null;

            if (!this.container) {
                console.error(`StatisticsTable: Could not find container '${selector}' in view`, view);
                return;
            }

            this._init();
        }

        /**
         * Initializes the underlying Tabulator instance and binds lifecycle events.
         * @private
         * @returns {void}
         */
        _init() {
            const container = this.container;
            if (!container) {
                return;
            }

            const { showFooter = true, ...tabulatorCustomOptions } = this.customOptions;
            const footerEnabled = Boolean(showFooter);
            const self = this;

            const configPromise = fetchUserPluginConfig().then(function (config) {
                return StatisticsTable.getSavedOptions(config, self.baseId);
            }).catch(function () {
                return /** @type {{paginationSize?: number, initialSort?: Array<{column: string, dir: 'asc'|'desc'}>, columnOrder?: Array<string>}} */ ({});
            });

            const defaultOptions = {
                ajaxURL: this.endpoint,
                pagination: true,
                paginationMode: 'remote',
                paginationSize: 25,
                paginationCounter: "rows",
                paginationSizeSelector: [25, 50, 100, 250, 500],
                sortMode: 'remote',
                filterMode: 'remote',
                headerFilterLiveFilterDelay: 350,
                layout: 'fitDataFill',
                placeholder: 'No records found',
                movableColumns: true,
                columns: this.columns,
                /**
                 * @param {string} url
                 * @param {any} config
                 * @param {any} reqParams
                 */
                ajaxRequestFunc: async function (url, config, reqParams) {
                    let effectivePageSize = reqParams.size || 25;
                    let effectiveSort = reqParams.sort;

                    if (self._isInitialLoad) {
                        self._isInitialLoad = false;
                        const saved = await configPromise;

                        const savedOrder = saved.columnOrder;
                        if (Array.isArray(savedOrder) && savedOrder.length > 0) {
                            self._pendingColumnOrder = savedOrder;
                            self._applyPendingColumnOrder();
                        }

                        if (saved.paginationSize) {
                            effectivePageSize = saved.paginationSize;
                        }

                        if (saved.initialSort && saved.initialSort.length > 0) {
                            effectiveSort = [
                                {
                                    field: saved.initialSort[0].column,
                                    dir: saved.initialSort[0].dir
                                }
                            ];
                        }

                        if (saved.paginationSize || (saved.initialSort && saved.initialSort.length > 0)) {
                            self._pendingSavedState = saved;
                        }
                    }

                    /** @type {Record<string, any>} */
                    const queryParams = {
                        StartIndex: ((reqParams.page || 1) - 1) * effectivePageSize,
                        Limit: effectivePageSize
                    };

                    if (effectiveSort && effectiveSort.length > 0) {
                        queryParams.SortBy = effectiveSort[0].field;
                        queryParams.SortOrder = effectiveSort[0].dir === 'desc' ? 'Descending' : 'Ascending';
                    }

                    if (reqParams.filter && reqParams.filter.length > 0) {
                        /** @type {Record<string, string>} */
                        const filterMap = {};
                        reqParams.filter.forEach(function (/** @type {any} */ f) {
                            if (f.value !== undefined && f.value !== null && f.value !== false && String(f.value).trim() !== '') {
                                filterMap[f.field] = String(f.value).trim();
                            }
                        });

                        if (Object.keys(filterMap).length > 0) {
                            queryParams.Filters = JSON.stringify(filterMap);
                        }
                    }

                    if (self.getExtraParamsFn !== null && typeof self.getExtraParamsFn === 'function') {
                        Object.assign(queryParams, self.getExtraParamsFn(reqParams));
                    }

                    const apiUrl = ApiClient.getUrl(self.endpoint, queryParams);
                    const response = await ApiClient.getJSON(apiUrl);

                    const items = Array.isArray(response) ? response : (response.Items || []);
                    const totalCount = Array.isArray(response) ? response.length : (response.TotalRecordCount || 0);

                    return {
                        last_page: Math.max(1, Math.ceil(totalCount / effectivePageSize)),
                        data: items
                    };
                }
            };

            const mergedOptions = Object.assign({}, defaultOptions, tabulatorCustomOptions);
            this.table = new Tabulator(container, mergedOptions);

            this.table.on('tableBuilt', function () {
                self._isTableBuilt = true;
                self._attachTopScrollbar();
                if (footerEnabled) {
                    self._attachBottomFooterMirror();
                }
                self._applyPendingColumnOrder();
            });

            this.table.on('dataLoaded', function () {
                if (!self._pendingSavedState || !self.table) {
                    return;
                }
                const saved = self._pendingSavedState;
                self._pendingSavedState = null;

                self._isApplyingSavedState = true;
                try {
                    if (saved.paginationSize && self.table.getPageSize() !== saved.paginationSize) {
                        self.table.setPageSize(saved.paginationSize);
                    }
                    if (saved.initialSort && saved.initialSort.length > 0) {
                        self.table.setSort(saved.initialSort[0].column, saved.initialSort[0].dir);
                    }
                } finally {
                    self._isApplyingSavedState = false;
                }
            });

            /** @param {Array<any>} sorters */
            this.table.on('dataSorting', function (sorters) {
                if (self._isApplyingSavedState) {
                    return;
                }
                if (sorters && sorters.length > 0) {
                    StatisticsTable.saveTableSortEntry(self.baseId, {
                        SortBy: sorters[0].field,
                        SortOrder: sorters[0].dir === 'desc' ? 'Descending' : 'Ascending'
                    });
                }
            });

            /** @param {number} pageSize */
            this.table.on('pageSizeChanged', function (pageSize) {
                if (self._isApplyingSavedState) {
                    return;
                }
                StatisticsTable.saveTableSortEntry(self.baseId, {
                    PageSize: pageSize
                });
            });

            this.table.on('columnMoved', function () {
                if (self._isApplyingSavedState || !self.table) {
                    return;
                }

                const currentOrder = self.table.getColumns()
                    .map(function (/** @type {any} */ col) {
                        return col.getField();
                    })
                    .filter(function (/** @type {any} */ field) {
                        return Boolean(field);
                    });

                StatisticsTable.saveTableSortEntry(self.baseId, {
                    ColumnOrder: currentOrder
                });
            });
        }

        /**
         * Updates the table column definitions and reapplies any saved column order.
         * @param {Array<Record<string, any>>} columns - Tabulator column definition objects.
         * @returns {void}
         */
        setColumns(columns) {
            this.columns = columns;
            if (!this.table) {
                return;
            }

            if (this._isTableBuilt) {
                const self = this;
                fetchUserPluginConfig().then(function (config) {
                    if (!self.table) {
                        return;
                    }
                    const saved = StatisticsTable.getSavedOptions(config, self.baseId);
                    const colsToApply = (saved.columnOrder && saved.columnOrder.length > 0)
                        ? StatisticsTable.applySavedColumnOrder(columns, saved.columnOrder)
                        : columns;

                    self._isApplyingSavedState = true;
                    try {
                        self.table.setColumns(colsToApply);
                    } finally {
                        self._isApplyingSavedState = false;
                    }
                }).catch(function () {
                    if (self.table) {
                        self.table.setColumns(columns);
                    }
                });
            } else {
                this.table.setColumns(columns);
            }
        }

        /**
         * Triggers a reload/update of the table data via Tabulator's `setData`.
         * @param {any} [source] - Optional data source or URL.
         * @param {any} [params] - Optional request parameters.
         * @param {any} [config] - Optional request configuration.
         * @returns {Promise<any>}
         */
        setData(source, params, config) {
            if (this.table) {
                return this.table.setData(source, params, config);
            }
            return Promise.resolve();
        }

        /**
         * Reloads the table data using the current endpoint, pagination, sort, and filter state.
         * @returns {Promise<any>}
         */
        reload() {
            return this.setData();
        }

        /**
         * Applies a deferred saved column order once Tabulator finishes building.
         * @private
         * @returns {void}
         */
        _applyPendingColumnOrder() {
            if (!this.table || !this._isTableBuilt || !Array.isArray(this._pendingColumnOrder) || this._pendingColumnOrder.length === 0) {
                return;
            }

            const orderToApply = this._pendingColumnOrder;
            this._pendingColumnOrder = null;

            this._isApplyingSavedState = true;
            try {
                const reorderedCols = StatisticsTable.applySavedColumnOrder(this.columns, orderToApply);
                this.table.setColumns(reorderedCols);
            } finally {
                this._isApplyingSavedState = false;
            }
        }

        /**
         * Adds a synchronized top horizontal scrollbar to the table container when needed.
         * @private
         * @returns {void}
         */
        _attachTopScrollbar() {
            const container = this.container;
            const table = this.table;
            if (!container || !table) {
                return;
            }

            const tableHolder = /** @type {HTMLElement | null} */ (container.querySelector('.tabulator-tableholder'));
            const header = /** @type {HTMLElement | null} */ (container.querySelector('.tabulator-header'));
            if (!tableHolder || !header || !header.parentNode) {
                return;
            }

            const holderEl = tableHolder;
            const topScroll = document.createElement('div');
            topScroll.className = 'tabulator-top-scrollbar';

            const topScrollInner = document.createElement('div');
            topScrollInner.className = 'tabulator-top-scrollbar-inner';
            topScroll.appendChild(topScrollInner);

            header.parentNode.insertBefore(topScroll, header);

            let isSyncing = false;

            topScroll.addEventListener('scroll', function () {
                if (isSyncing) return;
                isSyncing = true;
                holderEl.scrollLeft = topScroll.scrollLeft;
                isSyncing = false;
            });

            holderEl.addEventListener('scroll', function () {
                if (isSyncing) return;
                isSyncing = true;
                topScroll.scrollLeft = holderEl.scrollLeft;
                isSyncing = false;
            });

            function syncWidth() {
                const tableEl = /** @type {HTMLElement | null} */ (holderEl.querySelector('.tabulator-table'));
                const contentWidth = tableEl ? tableEl.scrollWidth : holderEl.scrollWidth;
                topScrollInner.style.width = contentWidth + 'px';
                topScroll.style.display = contentWidth > holderEl.clientWidth ? 'block' : 'none';
            }

            this._topScrollResizeHandler = syncWidth;
            table.on('renderComplete', syncWidth);
            table.on('columnResized', syncWidth);
            window.addEventListener('resize', syncWidth);
        }

        /**
         * Mirrors Tabulator's native `.tabulator-footer` (Page Size -> Last) at the bottom of the grid.
         * @private
         * @returns {void}
         */
        _attachBottomFooterMirror() {
            const container = this.container;
            const table = this.table;
            if (!container || !table) {
                return;
            }

            const sourceFooter = /** @type {HTMLElement | null} */ (container.querySelector('.tabulator-footer'));
            if (!sourceFooter) {
                return;
            }
            const footerEl = sourceFooter;

            const existing = container.querySelector('.tabulator-footer-mirror');
            if (existing) {
                existing.remove();
            }

            const mirror = document.createElement('div');
            mirror.className = 'tabulator-footer-mirror';
            container.appendChild(mirror);

            function syncMirror() {
                mirror.innerHTML = footerEl.innerHTML;

                const srcSelect = /** @type {HTMLSelectElement | null} */ (footerEl.querySelector('.tabulator-page-size'));
                const dstSelect = /** @type {HTMLSelectElement | null} */ (mirror.querySelector('.tabulator-page-size'));
                if (srcSelect && dstSelect) {
                    dstSelect.value = srcSelect.value;
                    dstSelect.style.marginLeft = '8px';
                    dstSelect.addEventListener('change', function () {
                        const nextSize = Number(dstSelect.value);
                        if (!Number.isNaN(nextSize) && nextSize > 0) {
                            table.setPageSize(nextSize);
                        }
                    });
                }

                const buttons = mirror.querySelectorAll('button.tabulator-page');
                buttons.forEach(function (node) {
                    const btn = /** @type {HTMLButtonElement} */ (node);
                    btn.addEventListener('click', function () {
                        if (btn.disabled) {
                            return;
                        }
                        const pageAttr = btn.getAttribute('data-page');
                        if (!pageAttr) {
                            return;
                        }
                        if (pageAttr === 'first') {
                            table.setPage(1);
                        } else if (pageAttr === 'prev') {
                            table.previousPage();
                        } else if (pageAttr === 'next') {
                            table.nextPage();
                        } else if (pageAttr === 'last') {
                            table.setPage('last');
                        } else {
                            table.setPage(Number(pageAttr));
                        }
                    });
                });
            }

            if (this._footerObserver) {
                this._footerObserver.disconnect();
            }
            this._footerObserver = new MutationObserver(syncMirror);
            this._footerObserver.observe(footerEl, { childList: true, subtree: true, attributes: true, characterData: true });

            table.on('dataLoaded', syncMirror);
            table.on('pageLoaded', syncMirror);
            table.on('pageSizeChanged', syncMirror);

            syncMirror();
        }

        /**
         * Destroys the underlying Tabulator instance and cleans up observers/listeners.
         * @returns {void}
         */
        destroy() {
            if (this._footerObserver) {
                this._footerObserver.disconnect();
                this._footerObserver = null;
            }
            if (this._topScrollResizeHandler) {
                window.removeEventListener('resize', this._topScrollResizeHandler);
                this._topScrollResizeHandler = null;
            }
            if (this.table) {
                this.table.destroy();
                this.table = null;
            }
        }

        /**
         * Updates or inserts a table state entry in `TableInfoEntries` and persists the user config.
         * @param {string} baseId
         * @param {Record<string, any>} updates
         * @returns {void}
         */
        static saveTableSortEntry(baseId, updates) {
            fetchUserPluginConfig().then(function (config) {
                if (!config.TableInfoEntries) {
                    config.TableInfoEntries = [];
                }

                let entry = config.TableInfoEntries.find(function (/** @type {any} */ item) {
                    return item.TableId === baseId;
                });

                if (!entry) {
                    entry = { TableId: baseId };
                    config.TableInfoEntries.push(entry);
                }

                Object.assign(entry, updates);
                persistUserPluginConfig(config);
            });
        }

        /**
         * Extracts saved Tabulator pagination size, sort, and column order options for a table.
         * @param {Record<string, any> | null | undefined} config
         * @param {string} baseId
         * @returns {{paginationSize?: number, initialSort?: Array<{column: string, dir: 'asc'|'desc'}>, columnOrder?: Array<string>}}
         */
        static getSavedOptions(config, baseId) {
            /** @type {{paginationSize?: number, initialSort?: Array<{column: string, dir: 'asc'|'desc'}>, columnOrder?: Array<string>}} */
            const savedOptions = {};
            if (!config || !config.TableInfoEntries) {
                return savedOptions;
            }

            const entry = config.TableInfoEntries.find(function (/** @type {any} */ item) {
                return item.TableId === baseId;
            });

            if (entry) {
                if (entry.PageSize && entry.PageSize > 0) {
                    savedOptions.paginationSize = entry.PageSize;
                }
                if (entry.SortBy) {
                    savedOptions.initialSort = [
                        {
                            column: entry.SortBy,
                            dir: /** @type {'asc'|'desc'} */ ((entry.SortOrder || '').toLowerCase() === 'descending' ? 'desc' : 'asc')
                        }
                    ];
                }
                if (entry.ColumnOrder) {
                    savedOptions.columnOrder = entry.ColumnOrder;
                }
            }

            return savedOptions;
        }

        /**
         * Reorders a Tabulator column definition array to match a saved list of field names.
         * @param {Array<Record<string, any>>} colDefs
         * @param {Array<string> | null | undefined} savedOrder
         * @returns {Array<Record<string, any>>}
         */
        static applySavedColumnOrder(colDefs, savedOrder) {
            if (!Array.isArray(colDefs) || !Array.isArray(savedOrder) || savedOrder.length === 0) {
                return colDefs;
            }

            const byField = new Map();
            /** @type {Array<Record<string, any>>} */
            const withoutField = [];

            colDefs.forEach(function (col) {
                if (col && col.field) {
                    byField.set(col.field, col);
                } else {
                    withoutField.push(col);
                }
            });

            /** @type {Array<Record<string, any>>} */
            const ordered = [];
            savedOrder.forEach(function (field) {
                if (byField.has(field)) {
                    ordered.push(byField.get(field));
                    byField.delete(field);
                }
            });

            byField.forEach(function (col) {
                ordered.push(col);
            });

            return ordered.concat(withoutField);
        }

        /**
         * Wraps HTML content in a container element, attaches image load layout handlers, and observes lazy images.
         * @param {any} cell
         * @param {string} html
         * @returns {HTMLDivElement|string}
         */
        static formatHtmlWithImages(cell, html) {
            if (!html) {
                return "";
            }

            const wrapper = document.createElement("div");
            wrapper.innerHTML = html;

            const images = wrapper.querySelectorAll("img");
            images.forEach(function (img) {
                img.addEventListener("load", function () {
                    const row = cell.getRow();
                    if (row) {
                        row.normalizeHeight();
                    }

                    const col = cell.getColumn();
                    if (col) {
                        col.setWidth(true);
                    }
                }, { once: true });

                if (img.hasAttribute("data-src")) {
                    lazyImageObserver.observe(img);
                }
            });

            return wrapper;
        }

        /**
         * Creates a Tabulator tooltip callback that prefers `SortBy` on a row property before falling back to cell text.
         * @param {string} dataProperty
         * @returns {(e: Event, cell: any) => string}
         */
        static createTextTooltip(dataProperty) {
            return function (e, cell) {
                const data = cell.getRow().getData();
                const prop = data[dataProperty];
                if (prop && prop.SortBy) {
                    return prop.SortBy;
                }
                const cellEl = /** @type {HTMLElement | null} */ (cell.getElement());
                return cellEl ? cellEl.innerText.trim() : "";
            };
        }

        /**
         * Builds the Tabulator column definitions for the TV series progress table.
         * @returns {Array<Record<string, any>>}
         */
        static getTVProgressColumns() {
            return [
                {
                    title: "TV Series (Premiere Year)",
                    field: "Name",
                    sorter: "string",
                    hozAlign: "left",
                    headerSort: true,
                    variableHeight: false,
                    headerFilter: "input",
                    headerFilterPlaceholder: "Filter series...",
                    tooltip: function (/** @type {Event} */ e, /** @type {any} */ cell) {
                        const info = cell.getRow().getData();
                        return `${info.Name} (${info.PremiereYear})`;
                    },
                    formatter: function (/** @type {any} */ cell) {
                        const item = cell.getRow().getData();
                        const yearString = (item.PremiereYear && item.PremiereYear > 0)
                            ? `(${item.PremiereYear})`
                            : "";

                        const wrapper = document.createElement("span");
                        wrapper.style.fontWeight = "500";
                        wrapper.innerHTML = `${item.Name} <span style="opacity: 0.6; font-size: 0.9em; margin-left: 4px;">${yearString}</span>`;
                        return wrapper;
                    }
                },
                {
                    title: 'Progress <span class="infoBlock" id="episodesInfo" style="margin-left: 6px; cursor: pointer;"><i class="md-icon">info</i></span>',
                    field: "EpisodeProgess",
                    sorter: "number",
                    hozAlign: "left",
                    headerSort: true,
                    variableHeight: false,
                    tooltip: function (/** @type {Event} */ e, /** @type {any} */ cell) {
                        const info = cell.getRow().getData();
                        return info.Episodes ? info.Episodes.String : "";
                    },
                    formatter: function (/** @type {any} */ cell) {
                        const info = cell.getRow().getData();
                        const el = cell.getElement();

                        if (el && info.Episodes && typeof info.Episodes.Percent === "number") {
                            const progressClass = calculateProgressClass(info.Episodes.Percent);
                            if (progressClass) {
                                el.classList.add(progressClass);
                            }
                        }

                        return info.Episodes ? info.Episodes.String : "";
                    }
                },
                {
                    title: "Score",
                    field: "Score",
                    sorter: "number",
                    hozAlign: "left",
                    headerSort: true,
                    variableHeight: false,
                    tooltip: function (/** @type {Event} */ e, /** @type {any} */ cell) {
                        const info = cell.getRow().getData();
                        return `${info.ScoreStr}/10`;
                    },
                    formatter: function (/** @type {any} */ cell) {
                        const info = cell.getRow().getData();
                        return `${info.ScoreStr}/10`;
                    }
                },
                {
                    title: "Series Status",
                    field: "Status",
                    sorter: "string",
                    hozAlign: "left",
                    headerSort: true,
                    variableHeight: false,
                    headerFilter: "list",
                    headerFilterParams: {
                        values: {
                            "": "All",
                            "Continuing": "Continuing",
                            "Ended": "Ended"
                        }
                    },
                    tooltip: function (/** @type {Event} */ e, /** @type {any} */ cell) {
                        return cell.getRow().getData().SeriesStatus || "";
                    },
                    formatter: function (/** @type {any} */ cell) {
                        return cell.getRow().getData().SeriesStatus || "";
                    }
                }
            ];
        }

        /**
         * Builds the column configuration array for the media Tabulator table.
         * @param {Object} [options={}]
         * @param {string} [options.parentName=""]
         * @param {boolean} [options.showOnServer=false]
         * @param {boolean} [options.showMissing=false]
         * @param {boolean} [options.showStreaming=false]
         * @param {boolean} [options.isUserBasedTable=false]
         * @param {boolean} [options.showValidation=false]
         * @returns {Array<Record<string, any>>}
         */
        static getMediaColumns(options = {}) {
            const resolvedOptions = {
                parentName: "",
                showOnServer: false,
                showMissing: false,
                showStreaming: false,
                isUserBasedTable: false,
                showValidation: false,
                ...options
            };

            /** @type {Array<Record<string, any>>} */
            const columns = [
                {
                    title: "Name",
                    field: "DisplayName.SortBy",
                    sorter: "string",
                    headerFilter: "input",
                    headerFilterPlaceholder: "Filter name...",
                    hozAlign: "left",
                    headerSort: true,
                    variableHeight: false,
                    tooltip: StatisticsTable.createTextTooltip("DisplayName"),
                    formatter: function (/** @type {any} */ cell) {
                        const data = cell.getRow().getData();
                        return StatisticsTable.formatHtmlWithImages(cell, data.DisplayName ? data.DisplayName.Text : "");
                    }
                },
                {
                    title: resolvedOptions.parentName,
                    field: "ParentName.SortBy",
                    sorter: "string",
                    headerFilter: "input",
                    headerFilterPlaceholder: `Filter ${resolvedOptions.parentName}...`,
                    hozAlign: "left",
                    headerSort: true,
                    variableHeight: false,
                    tooltip: StatisticsTable.createTextTooltip("ParentName"),
                    formatter: function (/** @type {any} */ cell) {
                        const data = cell.getRow().getData();
                        return StatisticsTable.formatHtmlWithImages(cell, data.ParentName ? data.ParentName.Text : "");
                    }
                },
                {
                    title: "Premiere Date",
                    field: "PremiereDate",
                    sorter: "date",
                    hozAlign: "left",
                    headerSort: true,
                    variableHeight: false,
                    tooltip: StatisticsTable.createTextTooltip("PremiereDate"),
                    formatter: function (/** @type {any} */ cell) {
                        const data = cell.getRow().getData();
                        const el = cell.getElement();

                        if (el && resolvedOptions.showMissing && data.SearchLocation && data.SearchLocation.Text !== "" && data.PremiereDate) {
                            const statusClass = calculateMediaStatusClass(new Date(data.PremiereDate));
                            if (statusClass) {
                                el.classList.add(statusClass);
                            }
                        }

                        return data.PremiereDate || "";
                    }
                }
            ];

            if (resolvedOptions.showOnServer) {
                columns.push(
                    {
                        title: "Resolution",
                        field: "ResolutionDetail",
                        sorter: "string",
                        headerFilter: "input",
                        headerFilterPlaceholder: "Filter resolution...",
                        hozAlign: "left",
                        headerSort: true,
                        variableHeight: false,
                        tooltip: StatisticsTable.createTextTooltip("ResolutionDetail"),
                        formatter: function (/** @type {any} */ cell) {
                            return cell.getRow().getData().ResolutionDetail || "";
                        }
                    },
                    {
                        title: "Codec",
                        field: "Codec",
                        sorter: "string",
                        headerFilter: "input",
                        headerFilterPlaceholder: "Filter codec...",
                        hozAlign: "left",
                        headerSort: true,
                        variableHeight: false,
                        tooltip: StatisticsTable.createTextTooltip("Codec"),
                        formatter: function (/** @type {any} */ cell) {
                            return cell.getRow().getData().Codec || "";
                        }
                    },
                    {
                        title: "Dolby Vision Profile",
                        field: "DolbyVisionProfile",
                        sorter: "string",
                        headerFilter: "input",
                        headerFilterPlaceholder: "Filter Dolby Vision profile...",
                        hozAlign: "left",
                        headerSort: true,
                        tooltip: StatisticsTable.createTextTooltip("DolbyVisionProfile"),
                        formatter: function (/** @type {any} */ cell) {
                            return cell.getRow().getData().DolbyVisionProfile || "";
                        }
                    },
                    {
                        title: "Subtitle Codec",
                        field: "SubtitleCodec",
                        sorter: "string",
                        headerFilter: "input",
                        headerFilterPlaceholder: "Filter subtitle codec...",
                        hozAlign: "left",
                        headerSort: true,
                        variableHeight: false,
                        tooltip: StatisticsTable.createTextTooltip("SubtitleCodec"),
                        formatter: function (/** @type {any} */ cell) {
                            return cell.getRow().getData().SubtitleCodec || "";
                        }
                    }
                );
            }

            if (resolvedOptions.showStreaming && !resolvedOptions.isUserBasedTable) {
                columns.push({
                    title: "Streaming Provider(s)",
                    field: "StreamingProviders.SortBy",
                    headerSort: false,
                    sorter: "string",
                    hozAlign: "left",
                    variableHeight: true,
                    tooltip: StatisticsTable.createTextTooltip("StreamingProviders"),
                    formatter: function (/** @type {any} */ cell) {
                        const data = cell.getRow().getData();
                        return StatisticsTable.formatHtmlWithImages(cell, data.StreamingProviders ? data.StreamingProviders.Text : "");
                    }
                });
            }

            if (resolvedOptions.showMissing && !resolvedOptions.isUserBasedTable) {
                columns.push({
                    title: "Search Locations",
                    field: "SearchLocation.SortBy",
                    sorter: "string",
                    hozAlign: "left",
                    headerSort: false,
                    tooltip: StatisticsTable.createTextTooltip("SearchLocation"),
                    formatter: function (/** @type {any} */ cell) {
                        const data = cell.getRow().getData();
                        return data.SearchLocation ? data.SearchLocation.Text : "";
                    }
                });
            }

            if (resolvedOptions.showOnServer && resolvedOptions.showValidation) {
                columns.push({
                    title: "Validation",
                    field: "Validation",
                    sorter: "string",
                    minWidth: 195,
                    hozAlign: "left",
                    headerSort: true,
                    variableHeight: false,
                    headerFilterPlaceholder: "Validation issues...",
                    headerFilter: function (/** @type {any} */ cell, /** @type {any} */ onRendered, /** @type {(val: any) => void} */ success) {
                        const label = document.createElement("label");
                        label.className = "emby-checkbox-label";
                        label.style.setProperty("margin", "4px 0 0 0", "important");
                        label.style.setProperty("width", "auto", "important");
                        label.style.setProperty("white-space", "nowrap", "important");
                        label.style.setProperty("text-align", "left", "important");
                        label.innerHTML = `
        <input is="emby-checkbox" type="checkbox" />
        <span class="checkboxLabel">Has Validation issue?</span>
    `;

                        const checkbox = /** @type {HTMLInputElement | null} */ (label.querySelector("input"));
                        if (checkbox) {
                            checkbox.addEventListener("change", function () {
                                success(checkbox.checked ? "true" : "");
                            });
                        }

                        label.addEventListener("click", function (e) {
                            e.stopPropagation();
                        });

                        return label;
                    },
                    headerFilterLiveFilter: false,
                    tooltip: StatisticsTable.createTextTooltip("Validation"),
                    formatter: function (/** @type {any} */ cell) {
                        const data = cell.getRow().getData();
                        return data.Validation;
                    }
                });
            }

            if (resolvedOptions.showOnServer && !resolvedOptions.isUserBasedTable) {
                columns.push({
                    title: "Location on Server",
                    field: "ServerLocation.SortBy",
                    sorter: "string",
                    headerFilter: "input",
                    headerFilterPlaceholder: "Filter location...",
                    hozAlign: "left",
                    headerSort: true,
                    variableHeight: false,
                    tooltip: StatisticsTable.createTextTooltip("ServerLocation"),
                    formatter: function (/** @type {any} */ cell) {
                        const data = cell.getRow().getData();
                        return data.ServerLocation ? data.ServerLocation.Text : "";
                    }
                });
            }

            return columns;
        }
    }

    return StatisticsTable;
});
