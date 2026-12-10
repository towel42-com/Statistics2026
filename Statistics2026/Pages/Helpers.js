define([
    'mainTabsManager',
    'dialogHelper',
    'toast',
    'prompt',
    ApiClient.getUrl('web/configurationpage?name=Statistics2026_tabulator_tabulator.js'),
    'appRouter',
    'emby-button',
    'emby-tabs',
    'emby-checkbox'
],
    function (mainTabsManager, dialogHelper, toast, prompt, Tabulator, appRouter) {
        'use strict';

        /**
         * Unique plugin identifier for the Statistics2026 Emby plugin.
         * @type {string}
         */
        const pluginId = "23ADB024-F759-438F-B9A7-D5912A75596C";

        /**
         * Sends a GET request to retrieve JSON data from the specified URL.
         *
         * @async
         * @param {string} url_to_get - Target URL for the GET request.
         * @param {{ signal?: AbortSignal }} [options={}] - Optional request configuration.
         * @returns {Promise<*>} Parsed JSON response from the endpoint.
         */
        async function getStatistics2026Data(url_to_get, options = {}) {
            console.log("getStatistics2026Data Url = " + url_to_get);
            return ApiClient.ajax({
                type: "GET",
                url: url_to_get,
                dataType: "json",
                signal: options.signal
            });
        }

        /**
         * Fetches the current user's Statistics2026 plugin configuration from the server.
         *
         * @async
         * @returns {Promise<Record<string, any>>} The user plugin configuration object.
         */
        async function getUserPluginConfig() {
            const url = ApiClient.getUrl('/emby/Statistics2026/get_user_config');
            console.log(`getUserPluginConfig: ${url}`);

            return await ApiClient.getJSON(url);
        }

        /**
         * Persists updated user plugin configuration settings to the server.
         *
         * @async
         * @param {Record<string, any>} config - User plugin configuration object to save.
         * @returns {Promise<*>} Server response from the POST request.
         */
        async function updateUserPluginConfiguration(config) {
            const url = ApiClient.getUrl('/emby/Statistics2026/set_user_config');
            console.log(`updateUserPluginConfiguration: ${url}`);

            const payload = JSON.stringify(config);
            return await ApiClient.ajax({
                type: 'POST',
                url: url,
                data: payload,
                contentType: 'application/json'
            });
        }

        /**
         * Checks the Statistics2026 database status and notifies the user if it is running or invalid.
         *
         * @async
         * @returns {Promise<boolean>} True if the database state is valid, otherwise false.
         */
        async function CheckForValidConfig() {
            const urlText = "/emby/Statistics2026/database_status";
            const url = ApiClient.getUrl(urlText);

            let response = await ApiClient.getJSON(url).catch(error => {
                const errorMessage = `'${error}' - '${urlText}'`;
                console.error("database_status failed:", errorMessage);
                showInfo("Problem connecting to back end", errorMessage, false);
                return null;
            });

            if (!response) {
                return false;
            }

            if (response.DBIsRunning && response.DBStateOK) {
                toast('Statistical analysis is currently running on the server.  Information may be out of date.');
                return true;
            }

            if (!response.DBStateOK) {
                let errorMessage = "";
                /** @type {any} */
                let systemStatusObj = null;

                systemStatusObj = await getSystemStatusAsync().catch(error => {
                    errorMessage = `'${error}'`;
                    console.error("getSystemStatus failed:", errorMessage);
                    return null;
                });

                let message = `<div>${response.DBStateMessage}</div>`;

                if (systemStatusObj != null) {
                    if (systemStatusObj.html != "" && systemStatusObj.html !== undefined) {
                        message += systemStatusObj.html;
                    }

                    if (systemStatusObj.error != "" && systemStatusObj.error !== undefined) {
                        errorMessage = systemStatusObj.error;
                    }
                }

                if (errorMessage != "" && errorMessage !== undefined) {
                    message += errorMessage;
                }

                const title = "Incomplete or Missing Database";
                showInfo(title, message, true);
            }
            return Boolean(response.DBStateOK);
        }

        /**
         * Checks whether debug-level logging is enabled in the Emby server configuration.
         *
         * @async
         * @returns {Promise<boolean>} True if debug logging is enabled, otherwise false.
         */
        async function isDebugLoggingEnabled() {
            try {
                const url = ApiClient.getUrl("/emby/System/Configuration");
                let sysConfig = await ApiClient.getJSON(url);
                return Boolean(sysConfig?.sysConfig?.EnableDebugLevelLogging);
            } catch (error) {
                console.error('Problem getting System Configuration', error);
                return false;
            }
        }

        /**
         * Determines whether diagnostic info should be shown based on plugin and server debug settings.
         *
         * @async
         * @param {Record<string, any>} [config] - Optional preloaded plugin configuration; fetched if omitted.
         * @returns {Promise<boolean>} True if diagnostic info is enabled and debug logging is active.
         */
        async function showDiagnosticInfo(config) {
            try {
                const resolvedConfig = config !== undefined
                    ? config
                    : await ApiClient.getPluginConfiguration(pluginId);

                if (!(await showDebugInfo(resolvedConfig)) || !(await isDebugLoggingEnabled())) {
                    return false;
                }

                return Boolean(resolvedConfig?.systemSettings?.showDiagnosticInfo);
            } catch (error) {
                console.error('Problem getting plugin configuration:', error);
                return false;
            }
        }

        /**
         * Determines whether debug info display is enabled in the plugin configuration.
         *
         * @async
         * @param {Record<string, any>} [config] - Optional preloaded plugin configuration; fetched if omitted.
         * @returns {Promise<boolean>} True if debug info is enabled, otherwise false.
         */
        async function showDebugInfo(config) {
            try {
                const resolvedConfig = config !== undefined
                    ? config
                    : await ApiClient.getPluginConfiguration(pluginId);

                return Boolean(resolvedConfig?.systemSettings?.showDebugInfo);
            } catch (error) {
                console.error('Problem getting plugin configuration:', error);
                return false;
            }
        }

        /**
         * Maps a numeric completion percentage to a corresponding progress CSS class.
         *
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
         * Calculates the rounded number of calendar days elapsed from a given date to today.
         *
         * @param {Date} date - Reference date to measure from.
         * @returns {number} Number of days between `date` and the start of today.
         */
        function numDaysTo(date) {
            const todayDT = new Date();
            const today = new Date(todayDT.getFullYear(), todayDT.getMonth(), todayDT.getDate());
            const numMS = today.getTime() - date.getTime();
            const msPerDay = 24 * 60 * 60 * 1000;

            const numDays = Math.round(numMS / msPerDay);
            return numDays;
        }

        /**
         * Maps the age of a media item's date to a status CSS class based on elapsed days.
         *
         * @param {Date} date - Media date used to calculate age in days.
         * @returns {string} Status CSS class name, or an empty string if the date is in the future.
         */
        function calculateMediaStatusClass(date) {
            const numDays = numDaysTo(date);

            if (numDays < 0)
                return ``;
            if (numDays <= 3)
                return `progress-green`;
            else if (numDays < 7)
                return `progress-darkGreen`;
            else if (numDays < 14)
                return `progress-yellow`;
            else if (numDays < 28)
                return `progress-orange`;
            else if (numDays < 42)
                return `progress-darkOrange`;
            else if (numDays < 56)
                return `progress-red`;
            else
                return `progress-darkRed`;
        }

        /**
         * Builds the Tabulator column definitions for the TV series progress table.
         *
         * @returns {Array<Record<string, any>>} Array of Tabulator column configuration objects.
         */
        function getTVProgressTabulatorColumns() {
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
                    /**
                     * @param {Event} e
                     * @param {any} cell
                     * @returns {string}
                     */
                    tooltip: function (e, cell) {
                        const info = cell.getRow().getData();
                        return info.Episodes ? info.Episodes.String : "";
                    },
                    /**
                     * @param {any} cell
                     * @returns {string}
                     */
                    formatter: function (cell) {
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
                    /**
                     * @param {Event} e
                     * @param {any} cell
                     * @returns {string}
                     */
                    tooltip: function (e, cell) {
                        return cell.getRow().getData().SeriesStatus || "";
                    },
                    /**
                     * @param {any} cell
                     * @returns {string}
                     */
                    formatter: function (cell) {
                        return cell.getRow().getData().SeriesStatus || "";
                    }
                }
            ];
        }

        /**
         * Active Tabulator instance for TV series progress, if initialized.
         * @type {any}
         */
        let tvProgressTable = null;

        /**
         * Initializes or reloads the TV series progress Tabulator table for a given user.
         *
         * @param {HTMLElement|Document} view - Root view container element.
         * @param {string} userName - Target user name for TV progress data.
         * @returns {void}
         */
        function LoadTVProgress(view, userName) {
            const titleEl = view.querySelector("#UserTitle");
            if (titleEl) {
                titleEl.innerHTML = "TV Series Progress for: " + userName;
            }

            const baseId = "TVSeriesProgress";
            const endpoint = "Statistics2026/tv_series_progress/" + encodeURIComponent(userName);

            const customOptions = {
                initialSort: [
                    { column: "EpisodeProgess", dir: "desc" }
                ]
            };

            if (tvProgressTable) {
                tvProgressTable.destroy();
                tvProgressTable = null;
            }

            tvProgressTable = loadTabulatorTable(
                view,
                baseId,
                endpoint,
                getTVProgressTabulatorColumns(),
                null,
                customOptions
            );
        }

        /**
         * Loads general summary statistics for a user and toggles loading indicators.
         *
         * @param {HTMLElement|Document} view - Root view container element.
         * @param {string} userName - Target user name.
         * @param {() => void} showLoadingFunc - Callback invoked when loading begins.
         * @param {() => void} hideLoadingFunc - Callback invoked once summary requests settle.
         * @returns {void}
         */
        function LoadUserSummaryStats(view, userName, showLoadingFunc, hideLoadingFunc) {
            showLoadingFunc();

            const titleEl = view.querySelector("#UserTitle");
            if (titleEl) {
                titleEl.innerHTML = "User Statistics for: " + userName;
            }

            const generalStatsEl = /** @type {HTMLElement | null} */ (view.querySelector("#generalStats"));
            if (generalStatsEl) {
                generalStatsEl.innerHTML = "";
            }

            /** @type {Array<Promise<any>>} */
            var pendingPromises = [];

            var generalStats = "";
            generalStats += getSummaryInfo(view, "total_time_watched", { user: userName, parameters: "?episodes=all", promises: pendingPromises });
            generalStats += getSummaryInfo(view, "total_watchable_time", { user: userName, parameters: "?episodes=all", promises: pendingPromises });

            if (generalStatsEl) {
                generalStatsEl.innerHTML = generalStats;
            }

            Promise.allSettled(pendingPromises).finally(() => {
                hideLoadingFunc();
            });
        }

        /**
         * Loads movie summary statistics and most-watched movie widgets for a user.
         *
         * @param {HTMLElement|Document} view - Root view container element.
         * @param {string} userName - Target user name.
         * @param {() => void} showLoadingFunc - Callback invoked when loading begins.
         * @param {() => void} hideLoadingFunc - Callback invoked once summary requests settle.
         * @returns {void}
         */
        function LoadUserMovieSummaryStats(view, userName, showLoadingFunc, hideLoadingFunc) {
            showLoadingFunc();

            const titleEl = view.querySelector("#UserTitle");
            if (titleEl) {
                titleEl.innerHTML = "Movie Summary Statistics for: " + userName;
            }

            const movieStatsEl = /** @type {HTMLElement | null} */ (view.querySelector("#movieStats"));
            if (movieStatsEl) {
                movieStatsEl.innerHTML = "";
            }

            /** @type {Array<Promise<any>>} */
            var pendingPromises = [];

            var movieStats = "";
            movieStats += getSummaryInfo(view, "total_movie_count", { user: userName, promises: pendingPromises });
            movieStats += getSummaryInfo(view, "total_movies_watched", { user: userName, promises: pendingPromises });
            movieStats += getSummaryInfo(view, "movie_favorite_years", { user: userName, promises: pendingPromises });
            movieStats += getSummaryInfo(view, "movie_favorite_genres", { user: userName, promises: pendingPromises });
            movieStats += getSummaryInfo(view, "total_time_watched", { user: userName, parameters: "?episodes=false", promises: pendingPromises, div: "total_movie_time_watched" });
            movieStats += getSummaryInfo(view, "total_watchable_time", { user: userName, parameters: "?episodes=false", promises: pendingPromises, div: "total_movie_watchable_time" });

            if (movieStatsEl) {
                movieStatsEl.innerHTML = movieStats;
            }

            const movieMostWatchedEl = /** @type {HTMLElement | null} */ (view.querySelector("#movieMostWatchedStats"));
            if (movieMostWatchedEl) {
                movieMostWatchedEl.innerHTML = "";
            }

            var movieMostWatchedStats = "";
            movieMostWatchedStats += getSummaryInfo(view, "last_seen", { user: userName, parameters: "?episodes=false", promises: pendingPromises, div: "last_seen_movies" });
            movieMostWatchedStats += getSummaryInfo(view, "most_watched_movies", { user: userName, promises: pendingPromises });

            if (movieMostWatchedEl) {
                movieMostWatchedEl.innerHTML = movieMostWatchedStats;
            }

            Promise.allSettled(pendingPromises).finally(() => {
                hideLoadingFunc();
            });
        }

        /**
         * Loads TV summary statistics and most-watched show widgets for a user.
         *
         * @param {HTMLElement|Document} view - Root view container element.
         * @param {string} userName - Target user name.
         * @param {() => void} showLoadingFunc - Callback invoked when loading begins.
         * @param {() => void} hideLoadingFunc - Callback invoked once summary requests settle.
         * @returns {void}
         */
        function LoadUserTVSummaryStats(view, userName, showLoadingFunc, hideLoadingFunc) {
            showLoadingFunc();

            const titleEl = view.querySelector("#UserTitle");
            if (titleEl) {
                titleEl.innerHTML = "TV Summary Statistics for: " + userName;
            }

            const showStatsEl = /** @type {HTMLElement | null} */ (view.querySelector("#showStats"));
            if (showStatsEl) {
                showStatsEl.innerHTML = "";
            }

            /** @type {Array<Promise<any>>} */
            var pendingPromises = [];

            var showStats = "";
            showStats += getSummaryInfo(view, "total_tv_count", { user: userName, promises: pendingPromises });
            showStats += getSummaryInfo(view, "total_tv_watched", { user: userName, promises: pendingPromises });
            showStats += getSummaryInfo(view, "total_series_finished", { user: userName, promises: pendingPromises });
            showStats += getSummaryInfo(view, "tv_favorite_genres", { user: userName, promises: pendingPromises });
            showStats += getSummaryInfo(view, "total_time_watched", { user: userName, parameters: "?episodes=true", promises: pendingPromises, div: "total_episode_time_watched" });
            showStats += getSummaryInfo(view, "total_watchable_time", { user: userName, parameters: "?episodes=true", promises: pendingPromises, div: "total_episode_watchable_time" });

            if (showStatsEl) {
                showStatsEl.innerHTML = showStats;
            }

            const seriesMostWatchedEl = /** @type {HTMLElement | null} */ (view.querySelector("#seriesMostWatchedStats"));
            if (seriesMostWatchedEl) {
                seriesMostWatchedEl.innerHTML = "";
            }

            var seriesMostWatchedStats = "";
            seriesMostWatchedStats += getSummaryInfo(view, "last_seen", { user: userName, parameters: "?episodes=true", promises: pendingPromises, div: "last_seen_tv" });
            seriesMostWatchedStats += getSummaryInfo(view, "most_watched_shows", { user: userName, promises: pendingPromises });

            if (seriesMostWatchedEl) {
                seriesMostWatchedEl.innerHTML = seriesMostWatchedStats;
            }

            Promise.allSettled(pendingPromises).finally(() => {
                hideLoadingFunc();
            });
        }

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
         * Wraps HTML content in a container element, attaches image load layout handlers, and observes lazy images.
         *
         * @param {any} cell - Tabulator cell component instance.
         * @param {string} html - Raw HTML string to render inside the cell.
         * @returns {HTMLDivElement|string} Container element with image listeners, or an empty string if `html` is falsy.
         */
        function formatHtmlWithImages(cell, html) {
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
         *
         * @param {string} dataProperty - Key on the row data object to inspect for a `SortBy` value.
         * @returns {(e: Event, cell: any) => string} Tooltip callback `(e, cell) => string`.
         */
        function createTextTooltip(dataProperty) {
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
         * Builds the column configuration array for the media Tabulator table.
         *
         * @param {Object} [options={}] - Configuration options for the table columns.
         * @param {string} [options.parentName=""] - Display title and filter label for the parent column.
         * @param {boolean} [options.showOnServer=false] - Whether to include the "On Server" column.
         * @param {boolean} [options.showMissing=false] - Whether to highlight or include missing status indicators.
         * @param {boolean} [options.showStreaming=false] - Whether to include the streaming availability column.
         * @param {boolean} [options.isUserBasedTable=false] - Whether the table is scoped to user-specific data.
         * @param {boolean} [options.showValidation=false] - Whether to include validation status columns.
         * @returns {Array<Record<string, any>>} Array of Tabulator column definition objects.
         */
        function getMediaTabulatorColumns(options = {}) {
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
                    tooltip: createTextTooltip("DisplayName"),
                    /**
                     * @param {any} cell
                     * @returns {HTMLDivElement|string}
                     */
                    formatter: function (cell) {
                        const data = cell.getRow().getData();
                        return formatHtmlWithImages(cell, data.DisplayName ? data.DisplayName.Text : "");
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
                    tooltip: createTextTooltip("ParentName"),
                    /**
                     * @param {any} cell
                     * @returns {HTMLDivElement|string}
                     */
                    formatter: function (cell) {
                        const data = cell.getRow().getData();
                        return formatHtmlWithImages(cell, data.ParentName ? data.ParentName.Text : "");
                    }
                },
                {
                    title: "Premiere Date",
                    field: "PremiereDate",
                    sorter: "date",
                    hozAlign: "left",
                    headerSort: true,
                    variableHeight: false,
                    tooltip: createTextTooltip("PremiereDate"),
                    /**
                     * @param {any} cell
                     * @returns {string}
                     */
                    formatter: function (cell) {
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
                        headerFilterPlaceholder: `Filter resolution...`,
                        hozAlign: "left",
                        headerSort: true,
                        variableHeight: false,
                        tooltip: createTextTooltip("ResolutionDetail"),
                        /**
                         * @param {any} cell
                         * @returns {string}
                         */
                        formatter: function (cell) {
                            return cell.getRow().getData().ResolutionDetail || "";
                        }
                    },
                    {
                        title: "Codec",
                        field: "Codec",
                        sorter: "string",
                        headerFilter: "input",
                        headerFilterPlaceholder: `Filter codec...`,
                        hozAlign: "left",
                        headerSort: true,
                        variableHeight: false,
                        tooltip: createTextTooltip("Codec"),
                        /**
                         * @param {any} cell
                         * @returns {string}
                         */
                        formatter: function (cell) {
                            return cell.getRow().getData().Codec || "";
                        }
                    },
                    {
                        title: "Dolby Vision Profile",
                        field: "DolbyVisionProfile",
                        sorter: "string",
                        headerFilter: "input",
                        headerFilterPlaceholder: `Filter Dolby Vision profile...`,
                        hozAlign: "left",
                        headerSort: true,
                        tooltip: createTextTooltip("DolbyVisionProfile"),
                        /**
                         * @param {any} cell
                         * @returns {string}
                         */
                        formatter: function (cell) {
                            return cell.getRow().getData().DolbyVisionProfile || "";
                        }
                    },
                    {
                        title: "Subtitle Codec",
                        field: "SubtitleCodec",
                        sorter: "string",
                        headerFilter: "input",
                        headerFilterPlaceholder: `Filter subtitle codec...`,
                        hozAlign: "left",
                        headerSort: true,
                        variableHeight: false,
                        tooltip: createTextTooltip("SubtitleCodec"),
                        /**
                         * @param {any} cell
                         * @returns {string}
                         */
                        formatter: function (cell) {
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
                    tooltip: createTextTooltip("StreamingProviders"),
                    /**
                     * @param {any} cell
                     * @returns {HTMLDivElement|string}
                     */
                    formatter: function (cell) {
                        const data = cell.getRow().getData();
                        return formatHtmlWithImages(cell, data.StreamingProviders ? data.StreamingProviders.Text : "");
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
                    tooltip: createTextTooltip("SearchLocation"),
                    /**
                     * @param {any} cell
                     * @returns {string}
                     */
                    formatter: function (cell) {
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
                    headerFilterPlaceholder: `Validation issues...`,
                    /**
                     * @param {any} cell
                     * @param {any} onRendered
                     * @param {(val: any) => void} success
                     * @param {any} cancel
                     * @param {any} editorParams
                     * @returns {HTMLElement}
                     */
                    headerFilter: function (cell, onRendered, success, cancel, editorParams) {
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
                    tooltip: createTextTooltip("Validation"),
                    /**
                     * @param {any} cell
                     * @returns {any}
                     */
                    formatter: function (cell) {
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
                    headerFilterPlaceholder: `Filter location...`,
                    hozAlign: "left",
                    headerSort: true,
                    variableHeight: false,
                    tooltip: createTextTooltip("ServerLocation"),
                    /**
                     * @param {any} cell
                     * @returns {string}
                     */
                    formatter: function (cell) {
                        const data = cell.getRow().getData();
                        return data.ServerLocation ? data.ServerLocation.Text : "";
                    }
                });
            }

            return columns;
        }

        /**
         * Requests system status details from the Statistics2026 backend.
         *
         * @async
         * @returns {Promise<Record<string, any>>} System status response object.
         */
        async function getSystemStatusAsync() {
            let urlText = `/Statistics2026/get_system_status`;
            console.info("get_system_status - '" + urlText + "'");
            var url = ApiClient.getUrl(urlText);

            let response = await ApiClient.getJSON(url);
            return response;
        }

        /**
         * Fetches system status and renders its HTML or error message into a target element.
         *
         * @async
         * @param {HTMLElement|Document} view - Root view container element.
         * @param {string} div - Element ID (without `#`) where status content is inserted.
         * @returns {Promise<void>}
         */
        async function insertSystemStatus(view, div) {
            let errorMessage = "";
            /** @type {any} */
            let systemStatusObj = null;

            systemStatusObj = await getSystemStatusAsync().catch(error => {
                errorMessage = `'${error}'`;
                console.error("getSystemStatus failed:", errorMessage);
                return null;
            });

            let message = '';

            if (systemStatusObj != null) {
                if (systemStatusObj.html != "" && systemStatusObj.html !== undefined) {
                    message += systemStatusObj.html;
                }

                if (systemStatusObj.error != "" && systemStatusObj.error !== undefined) {
                    errorMessage = systemStatusObj.error;
                }
            }

            if (errorMessage != "" && errorMessage !== undefined) {
                message += errorMessage;
            }

            const targetEl = view.querySelector("#" + div);
            if (targetEl) {
                targetEl.innerHTML = message;
            }
        }

        /**
         * Fetches last-run information for the specified background task keys.
         *
         * @async
         * @param {Array<string>} whichRuns - Task identifiers to query.
         * @returns {Promise<Record<string, any>>} Last-run status payload from the server.
         */
        async function getLastRunInfo(whichRuns) {
            var param = whichRuns.join(',');
            var urlText = `/Statistics2026/last_run_info?whichRuns=${param}`;
            console.info("last_run_info - '" + urlText + "'");
            var url = ApiClient.getUrl(urlText);

            let response = await ApiClient.getJSON(url);
            return response;
        }

        /**
         * Conditionally fetches and inserts last-run task info if enabled in user plugin settings.
         *
         * @async
         * @param {HTMLElement|Document} view - Root view container element.
         * @param {Array<string>} whichRuns - Task identifiers to query.
         * @param {string} div - Element ID (without `#`) to populate or hide.
         * @returns {Promise<void>}
         */
        async function insertGetLastRunInfo(view, whichRuns, div) {
            await getUserPluginConfig().then(function (config) {
                var item = /** @type {HTMLElement | null} */ (view.querySelector("#" + div));
                if (!item) {
                    return;
                }

                const targetItem = item;

                if (config.showLastRunInfo) {
                    targetItem.style.display = '';
                    getLastRunInfo(whichRuns).then(response => {
                        targetItem.innerHTML = response.html;
                    }).catch(error => {
                        var errorMessage = "'" + error + "' - '" + div + "' - '" + whichRuns.join(',') + "'";
                        console.error("insertGetLastRunInfo failed:", errorMessage);
                        targetItem.innerHTML = `<tr><td colspan="2">Error loading ${whichRuns} status</td></tr>`;
                    });
                }
                else {
                    targetItem.innerHTML = '';
                    targetItem.style.display = 'none';
                }
            });
        }
        /**
         * Returns a placeholder container element and asynchronously populates it with a summary widget.
         *
         * @param {HTMLElement|Document} view - Root view container element.
         * @param {string} whichSummary - Summary endpoint name under `/emby/Statistics2026/`.
         * @param {{ user?: string, parameters?: string, div?: string, promises?: Array<Promise<any>> | null }} [options={}] - Optional request and container settings.
         * @returns {string} HTML string for the placeholder `<div>` element.
         */
        function getSummaryInfo(view, whichSummary, { user = "", parameters = "", div = "", promises = null } = {}) {
            var urlText = "/emby/Statistics2026/" + whichSummary;
            if (user != "" && user !== undefined) {
                urlText += "/" + user;
            }
            urlText += parameters;
            console.info("getSummaryInfo - '" + urlText + "'");
            var url = ApiClient.getUrl(urlText);

            if (div == "") {
                div = whichSummary;
            }

            var requestPromise = ApiClient.getJSON(url).then(response => {
                const targetDiv = view.querySelector("#" + div);
                if (targetDiv) {
                    targetDiv.innerHTML = response.html;
                }

                if (Array.isArray(response.dynamicButtons)) {
                    response.dynamicButtons.forEach((/** @type {any} */ btn) => {
                        const btnEl = view.querySelector("#" + btn.id);
                        if (btnEl) {
                            btnEl.addEventListener("click",
                                function () {
                                    showInfo(btn.title, btn.info, true);
                                });
                        }
                    });
                }

                injectImageProxy(div, view);
            }).catch(error => {
                var errorMessage = "'" + error + "' - '" + div + "' - '" + urlText + "'";
                console.error("getSummaryInfo failed:", errorMessage);
            });

            if (Array.isArray(promises)) {
                promises.push(requestPromise);
            }

            return `<div name="${div}" id="${div}"></div>`;
        }

        /**
         * Appends the current API access token to proxied images (`img.image-proxy`) within a target scope.
         *
         * @param {string|Node} target - Element ID/selector string or DOM node containing target images.
         * @param {HTMLElement|Document|ParentNode|null} [view] - Root container used when resolving a string selector.
         * @returns {void}
         */
        function injectImageProxy(target, view) {
            /** @type {ParentNode | null} */
            let root = view || document;

            if (typeof target === 'string') {
                // Supports passing either "myDivId", "#myDivId", or ".myClass"
                const selector = (target.startsWith('#') || target.startsWith('.')) ? target : '#' + target;
                root = root ? root.querySelector(selector) : null;
                if (!root) {
                    return;
                }
            } else if (target instanceof Node && 'querySelectorAll' in target) {
                root = /** @type {ParentNode} */ (target);
            }

            if (!root || !('querySelectorAll' in root)) {
                return;
            }

            const token = ApiClient.accessToken();

            root.querySelectorAll('img.image-proxy:not([data-proxy-injected="true"])').forEach(function (imgNode) {
                const img = /** @type {HTMLImageElement} */ (imgNode);
                const baseUrl = img.dataset.src;
                if (!baseUrl || img.getAttribute('src')) {
                    return;
                }

                const separator = baseUrl.includes('?') ? '&' : '?';
                img.src = baseUrl + separator + 'api_key=' + encodeURIComponent(token);
                img.dataset.proxyInjected = 'true';
            });
        }

        /**
         * Cached user ID selected across Statistics2026 admin pages.
         * @type {string|null}
         */
        let adminPagesSelectedUserId = sessionStorage.getItem("Statistics2026_AdminPages_SelectedUserId");

        /**
         * Stores the selected user ID in memory and `sessionStorage` for admin pages.
         *
         * @param {string} userId - Emby user identifier to persist.
         * @returns {void}
         */
        function setAdminPagesSelectedUserId(userId) {
            adminPagesSelectedUserId = userId;
            if (userId) {
                sessionStorage.setItem('Statistics2026_AdminPages_SelectedUserId', userId);
            }
        }

        /**
         * Returns the currently selected user ID for Statistics2026 admin pages.
         *
         * @returns {string|null} Selected user ID, or null if none is set.
         */
        function getAdminPagesSelectedUserId() {
            return adminPagesSelectedUserId;
        }

        /**
         * Populates a `<select>` element with Emby users, restores selection, and triggers data loading.
         *
         * @param {HTMLElement|Document} view - Root view container element.
         * @param {string} comboBoxId - CSS selector for the target `<select>` element.
         * @param {(view: HTMLElement|Document, userId: string) => void} [loadDataFunc] - Optional callback invoked as `loadDataFunc(view, select.value)`.
         * @returns {void}
         */
        function loadUsers(view, comboBoxId, loadDataFunc) {
            ApiClient.getUsers().then(function (/** @type {Array<any>} */ users) {
                console.log(`users: ${users}`);
                var select = /** @type {HTMLSelectElement | null} */ (view.querySelector(comboBoxId));
                if (!select)
                    return;

                const targetSelect = select;

                users.forEach((user) => {
                    var option = document.createElement(`option`);
                    option.value = user.Id;
                    option.innerHTML = user.Name;
                    targetSelect.appendChild(option);
                });

                if (adminPagesSelectedUserId && targetSelect.querySelector(`option[value="${adminPagesSelectedUserId}"]`)) {
                    targetSelect.value = adminPagesSelectedUserId;
                } else if (users.length > 0) {
                    setAdminPagesSelectedUserId(users[0].Id);
                }

                if (typeof loadDataFunc === 'function' && targetSelect.value) {
                    loadDataFunc(view, targetSelect.value);
                }
            });
        }

        /**
         * Binds click-to-sort handlers to table header cells for a legacy HTML table.
         *
         * @param {HTMLElement|Document|null} view - Root view container element; defaults to `document`.
         * @param {string} baseId - Prefix ID used for `#${baseId}_table`.
         * @param {() => void} showLoadingFunc - Callback invoked when sorting starts.
         * @param {() => void} hideLoadingFunc - Callback invoked when sorting finishes.
         * @returns {void}
         */
        function setupSortability(view, baseId, showLoadingFunc, hideLoadingFunc) {
            const root = view || document;
            root.querySelectorAll(`#${baseId}_table thead th`).forEach((headerNode) => {
                const header = /** @type {HTMLTableCellElement} */ (headerNode);
                header.addEventListener('click', () => {
                    const columnType = header.getAttribute('data-type') || '';
                    let idx = header.cellIndex;
                    sortTable(idx, columnType, baseId, showLoadingFunc, hideLoadingFunc);
                });
            });
        }

        /**
         * Displays a single-button information dialog using `showInfoEx`.
         *
         * @param {string} title - Dialog title text.
         * @param {string} message - Message body (plain text or HTML).
         * @param {boolean} [isHtml=false] - Whether `message` should be treated as raw HTML instead of escaped text.
         * @returns {Promise<boolean>} Resolves when the dialog is dismissed.
         */
        function showInfo(title, message, isHtml = false) {
            let htmlContent = message;

            if (!isHtml) {
                const div = document.createElement('div');
                div.textContent = message;
                htmlContent = div.innerHTML;
            }

            return showInfoEx({
                title: title,
                html: htmlContent,
                confirmText: 'Got It'
            });
        }

        /**
         * Opens a customizable Emby modal dialog and resolves when confirmed, cancelled, or closed.
         *
         * @param {{ title?: string, html?: string, confirmText?: string, cancelText?: string }} [options={}] - Dialog configuration options.
         * @returns {Promise<boolean>} Resolves to `true` on confirm, or `false` on cancel/close.
         */
        function showInfoEx(options = {}) {
            return new Promise(function (resolve) {
                let isResolved = false;

                /** @param {boolean} result */
                function finish(result) {
                    if (isResolved) {
                        return;
                    }
                    isResolved = true;
                    resolve(result);
                }

                let footerButtonsHtml = '';
                if (options.cancelText) {
                    footerButtonsHtml += `<button is="emby-button" type="button" class="button-cancel raised btnCancel" style="margin-right: 10px; min-width: 80px;">${options.cancelText}</button>`;
                }

                const okButtonText = options.confirmText || (options.cancelText ? 'OK' : 'Got It');
                footerButtonsHtml += `<button is="emby-button" type="button" class="button-submit raised btnConfirm" style="min-width: 80px;">${okButtonText}</button>`;

                const footerStyle = (options.cancelText && options.confirmText)
                    ? 'display: flex; justify-content: flex-end; margin-top: 2em;'
                    : 'display: flex; justify-content: center; margin-top: 2em; width: 100%;';

                const dialogTemplate = `
            <div class="dialog dialog-fixedSize dialog-alert" style="padding: 2.2em; width: max-content; min-width: 280px; max-width: 90vw; border-radius: 6px; box-sizing: border-box;">
                <h2 class="dialogTitle" style="margin-top: 0; font-weight: 500; text-align: center; width: 100%;"></h2>
                <div class="dialogContent" style="margin: 1.5em 0; line-height: 1.5; font-size: 1.05em; height: auto;"></div>
                <div class="dialogFooter" style="${footerStyle}">
                    ${footerButtonsHtml}
                </div>
            </div>
        `;

                const containerDiv = document.createElement('div');
                containerDiv.innerHTML = dialogTemplate.trim();
                const targetDialog = /** @type {HTMLElement | null} */ (containerDiv.querySelector('.dialog'));

                if (!targetDialog) {
                    finish(false);
                    return;
                }

                const titleEl = targetDialog.querySelector('.dialogTitle');
                if (titleEl) {
                    titleEl.textContent = options.title || 'Notification';
                }

                const contentEl = targetDialog.querySelector('.dialogContent');
                if (contentEl) {
                    contentEl.innerHTML = options.html || '';
                }

                injectImageProxy(targetDialog);

                const confirmBtn = targetDialog.querySelector('.btnConfirm');
                if (confirmBtn) {
                    confirmBtn.addEventListener('click', function () {
                        finish(true);
                        dialogHelper.close(targetDialog);
                    });
                }

                if (options.cancelText) {
                    const cancelBtn = targetDialog.querySelector('.btnCancel');
                    if (cancelBtn) {
                        cancelBtn.addEventListener('click', function () {
                            finish(false);
                            dialogHelper.close(targetDialog);
                        });
                    }
                }
                targetDialog.addEventListener('close', function () {
                    finish(false);
                    targetDialog.remove();
                });

                document.body.appendChild(targetDialog);
                dialogHelper.open(targetDialog);
            });
        }

        /**
         * Tracks last-used sort directions per table ID and column index.
         * @type {Map<string, Map<number, 'asc'|'desc'>>}
         */
        const sortDirections = new Map();

        /**
         * Sorts rows of a legacy HTML table in place, updates header state, and persists sort preferences.
         *
         * @async
         * @param {number} columnIndex - Zero-based index of the column to sort by.
         * @param {string} dataType - Data type hint (`'number'`, `'date'`, `'progress'`, `'checkbox'`, or string).
         * @param {string} baseId - Prefix ID used for `#${baseId}_table` and `#${baseId}_status`.
         * @param {() => void} showLoadingFunc - Callback invoked when sorting starts.
         * @param {() => void} hideLoadingFunc - Callback invoked once sorting finishes.
         * @param {'asc'|'desc'} [forcedDir] - Optional explicit sort direction overriding toggle behavior.
         * @returns {Promise<void>}
         */
        async function sortTable(columnIndex, dataType, baseId, showLoadingFunc, hideLoadingFunc, forcedDir) {
            showLoadingFunc();

            var load_status = /** @type {HTMLElement | null} */ (document.querySelector('#' + baseId + '_status'));
            if (load_status !== undefined && load_status != null) {
                load_status.innerHTML = "Sorting Data...";
                load_status.style.display = '';
            }

            await new Promise(r => requestAnimationFrame(() => setTimeout(r, 0)));

            var tableId = baseId + '_table';
            const table = /** @type {HTMLTableElement | null} */ (document.getElementById(tableId));
            const tbody = table ? table.querySelector("tbody") : null;
            if (!table || !tbody) {
                if (load_status !== undefined && load_status != null) {
                    load_status.style.display = 'none';
                }
                hideLoadingFunc();
                return;
            }

            const rows = Array.from(tbody.querySelectorAll("tr"));

            let currentMap = sortDirections.get(tableId);
            if (currentMap === undefined) {
                sortDirections.set(tableId, new Map());
                currentMap = sortDirections.get(tableId);
            }

            /** @type {'asc'|'desc'} */
            let currentDirection = 'asc';
            if (forcedDir === undefined) {
                const existingDir = currentMap ? currentMap.get(columnIndex) : undefined;
                if (existingDir === undefined) {
                    currentDirection = 'asc';
                } else {
                    currentDirection = existingDir === 'asc' ? 'desc' : 'asc';
                }
            } else {
                currentDirection = forcedDir;
            }

            if (currentMap) {
                currentMap.set(columnIndex, currentDirection);
            }

            const headers = table.querySelectorAll("th");
            headers.forEach(th => th.classList.remove("asc", "desc"));
            if (headers[columnIndex]) {
                headers[columnIndex].classList.add(currentDirection);
            }

            getUserPluginConfig().then(function (config) {
                const targetHeader = headers[columnIndex];
                let columnName = targetHeader ? targetHeader.getAttribute('data-column') : null;
                const resolvedColumnName = columnName || "";

                if (!Array.isArray(config.TableInfoEntries)) {
                    config.TableInfoEntries = [];
                }

                let found = false;
                config.TableInfoEntries.forEach((/** @type {any} */ entry) => {
                    if (entry.TableId == baseId) {
                        entry.SortBy = resolvedColumnName;
                        entry.SortOrder = currentDirection;
                        found = true;
                    }
                });

                if (!found) {
                    config.TableInfoEntries.push({
                        TableId: baseId,
                        SortBy: resolvedColumnName,
                        SortOrder: currentDirection
                    });
                }
                updateUserPluginConfiguration(config);
            });

            setTimeout(() => {
                rows.sort((rowA, rowB) => {
                    const cellElA = /** @type {HTMLElement | undefined} */ (rowA.children[columnIndex]);
                    const cellElB = /** @type {HTMLElement | undefined} */ (rowB.children[columnIndex]);

                    let cellA = cellElA ? (cellElA.getAttribute('sort-value') || cellElA.textContent || '') : '';
                    cellA = cellA.trim();

                    let cellB = cellElB ? (cellElB.getAttribute('sort-value') || cellElB.textContent || '') : '';
                    cellB = cellB.trim();

                    if ((dataType != 'checkbox') && cellA == '' && cellB != '') {
                        return currentDirection === 'asc' ? -1 : 1;
                    }
                    if ((dataType != 'checkbox') && cellB == '') {
                        return currentDirection === 'asc' ? 1 : -1;
                    }

                    let diff = 0;
                    if (dataType === 'number') {
                        const numA = parseFloat(cellA.replace(/[^0-9.-]+/g, ""));
                        const numB = parseFloat(cellB.replace(/[^0-9.-]+/g, ""));
                        diff = currentDirection === 'asc' ? numA - numB : numB - numA;
                    } else if (dataType == 'date') {
                        const dateA = new Date(cellA).getTime();
                        const dateB = new Date(cellB).getTime();
                        diff = currentDirection === 'asc' ? dateA - dateB : dateB - dateA;
                    } else if (dataType == 'progress') {
                        const matchA = cellA.match(/(?<percent>\d+)\%/);
                        const matchB = cellB.match(/(?<percent>\d+)\%/);

                        const numA = (matchA && matchA.groups) ? +matchA.groups.percent : 0;
                        const numB = (matchB && matchB.groups) ? +matchB.groups.percent : 0;

                        diff = currentDirection === 'asc' ? numA - numB : numB - numA;
                    } else if (dataType == 'checkbox') {
                        const inputA = cellElA ? /** @type {HTMLInputElement | null} */ (cellElA.querySelector('input')) : null;
                        const inputB = cellElB ? /** @type {HTMLInputElement | null} */ (cellElB.querySelector('input')) : null;

                        const valA = inputA ? (inputA.checked ? 1 : 0) : 0;
                        const valB = inputB ? (inputB.checked ? 1 : 0) : 0;

                        diff = currentDirection === 'asc' ? valA - valB : valB - valA;
                    } else {
                        diff = currentDirection === 'asc'
                            ? cellA.localeCompare(cellB)
                            : cellB.localeCompare(cellA);
                    }
                    return diff;
                });

                tbody.innerHTML = "";
                rows.forEach(row => tbody.appendChild(row));
                if (load_status !== undefined && load_status != null) {
                    load_status.style.display = 'none';
                }
                hideLoadingFunc();
            }, 10);
        }

        /**
         * Configures a clickable table container so rows toggle adjacent `.detail-row` panels.
         *
         * @param {string} containerId - DOM element ID of the collapsible table wrapper.
         * @returns {void}
         */
        function initCollapsibleTable(containerId) {
            const container = /** @type {HTMLElement | null} */ (document.getElementById(containerId));
            if (!container)
                return;
            if (container.getAttribute("data-is-clickable") !== "true")
                return;

            if (container.dataset.listenerAttached === "true")
                return;

            container.dataset.listenerAttached = "true";

            const thead = /** @type {HTMLElement | null} */ (container.querySelector(`table thead`));
            if (thead) {
                const width = thead.getBoundingClientRect().width;
                container.style.minWidth = `${width}px`;
                thead.style.display = 'none';
            }

            container.addEventListener("click", (event) => {
                const target = /** @type {Element | null} */ (event.target);
                if (!target) {
                    return;
                }

                const clickableMetric = target.closest(".is-clickable");
                if (clickableMetric) {
                    event.stopPropagation();
                    console.log("Emby Metric Clicked:", (clickableMetric.textContent || "").trim());
                    return;
                }

                const mainRow = target.closest(".clickable-row");
                if (!mainRow)
                    return;

                let detailRow = mainRow.nextElementSibling;
                while (detailRow && !detailRow.classList.contains("detail-row")) {
                    detailRow = detailRow.nextElementSibling;
                }

                if (detailRow) {
                    mainRow.classList.toggle("open");
                    detailRow.classList.toggle("show");
                }
            });
        }

        /**
         * Extracts the requested configuration page `name` parameter from the URL hash or query string.
         *
         * @returns {string} Requested configuration page name, or an empty string if absent.
         */
        function getRequestedConfigurationPageName() {
            const hash = window.location.hash || '';
            const hashQueryIndex = hash.indexOf('?');
            if (hashQueryIndex !== -1) {
                const hashParams = new URLSearchParams(hash.substring(hashQueryIndex));
                const hashName = hashParams.get('name');
                if (hashName) {
                    return hashName;
                }
            }

            const searchParams = new URLSearchParams(window.location.search || '');
            return searchParams.get('name') || '';
        }

        /**
         * Horizontally aligns `#dynamicSubTabs` with the active top navigation tab within `.content-primary`.
         *
         * @param {HTMLElement|Document} [view] - Root view container element; defaults to `document`.
         * @returns {void}
         */
        function alignSubTabsToHeader(view) {
            const root = (view && typeof view.querySelector === 'function') ? view : document;
            const subTabsWrapper = /** @type {HTMLElement | null} */ (root.querySelector('#dynamicSubTabs'));
            const contentPrimary = /** @type {HTMLElement | null} */ (root.querySelector('.content-primary'));

            const allActiveTopTabs = document.querySelectorAll('.skinHeader .emby-tab-button-active');
            /** @type {HTMLElement | null} */
            let activeTopTab = null;
            for (let ii = 0; ii < allActiveTopTabs.length; ii++) {
                const tabEl = /** @type {HTMLElement} */ (allActiveTopTabs[ii]);
                if (tabEl.offsetParent !== null) {
                    activeTopTab = tabEl;
                    break;
                }
            }

            const headerSlider = activeTopTab ? activeTopTab.closest('.emby-tabs-slider') : null;

            if (!subTabsWrapper || !contentPrimary || !activeTopTab || !subTabsWrapper.isConnected) {
                return;
            }

            subTabsWrapper.style.setProperty('margin-left', '0px', 'important');

            const topTabRect = activeTopTab.getBoundingClientRect();
            const containerRect = contentPrimary.getBoundingClientRect();
            const subBarWidth = subTabsWrapper.getBoundingClientRect().width;

            if (containerRect.width === 0 || topTabRect.width === 0) {
                return;
            }

            const headerRight = headerSlider
                ? Math.min(headerSlider.getBoundingClientRect().right, containerRect.right)
                : containerRect.right;

            let offsetLeft = topTabRect.left - containerRect.left;

            if (topTabRect.left + subBarWidth > headerRight) {
                offsetLeft = topTabRect.right - subBarWidth - containerRect.left;
            }

            const maxOffset = Math.max(0, containerRect.width - subBarWidth);
            offsetLeft = Math.max(0, Math.min(offsetLeft, maxOffset));

            subTabsWrapper.style.setProperty('margin-left', `${Math.round(offsetLeft)}px`, 'important');
            subTabsWrapper.style.setProperty('margin-right', 'auto', 'important');
        }

        /**
         * Maps a tab hierarchy definition into `{ href, name }` items for `mainTabsManager`.
         *
         * @param {Array<Record<string, any>>} hierarchy - Top-level tab group definitions.
         * @returns {Array<{href: string, name: string}>} Normalized top-level tab descriptors.
         */
        function getTabsForHierarchy(hierarchy) {
            return hierarchy.map(function (group) {
                return {
                    href: group.href,
                    name: group.name
                };
            });
        }

        /**
         * Initializes top-level tabs and dynamic sub-tabs for a Statistics2026 view and keeps alignment synced.
         *
         * @param {HTMLElement & { _subTabResizeObserver?: ResizeObserver, _subTabResizeHandler?: () => void }} view - View element containing `.content-primary`.
         * @param {() => Array<Record<string, any>>} hierarchyFn - Factory returning an array of tab group objects (`{ name, href, subTabs }`).
         * @param {(pageName: string) => string} getTabUrlFn - Function `(pageName) => string` returning the route URL for a sub-tab page.
         * @returns {void}
         */
        function initTabSystem(view, hierarchyFn, getTabUrlFn) {
            const hierarchy = hierarchyFn();
            let activeGroupIndex = 0;
            let activeGroup = hierarchy[0];

            const currentPageName = getRequestedConfigurationPageName();

            for (let ii = 0; ii < hierarchy.length; ii++) {
                const subTabs = hierarchy[ii].subTabs || [];
                for (let jj = 0; jj < subTabs.length; jj++) {
                    if (subTabs[jj].page === currentPageName) {
                        activeGroupIndex = ii;
                        activeGroup = hierarchy[ii];
                        break;
                    }
                }
            }

            function getTabs() {
                return getTabsForHierarchy(hierarchy);
            }

            mainTabsManager.setTabs(view, activeGroupIndex, getTabs);

            const contentPrimary = /** @type {HTMLElement | null} */ (view.querySelector('.content-primary'));
            if (!contentPrimary) {
                return;
            }

            let subTabsWrapper = /** @type {HTMLElement | null} */ (view.querySelector('#dynamicSubTabs'));
            if (subTabsWrapper) {
                subTabsWrapper.remove();
            }

            const subTabs = (activeGroup && activeGroup.subTabs) ? activeGroup.subTabs : [];
            if (subTabs.length <= 1) {
                return;
            }

            const allHeaderSliders = document.querySelectorAll('.skinHeader .emby-tabs-slider');
            /** @type {HTMLElement | null} */
            let headerSlider = null;
            for (let ii = 0; ii < allHeaderSliders.length; ii++) {
                const sliderEl = /** @type {HTMLElement} */ (allHeaderSliders[ii]);
                if (sliderEl.offsetParent !== null) {
                    headerSlider = sliderEl;
                    break;
                }
            }

            const headerActiveBtn = headerSlider
                ? headerSlider.querySelector('.emby-tab-button-active')
                : document.querySelector('.skinHeader .emby-tab-button-active');
            const headerInactiveBtn = headerSlider
                ? headerSlider.querySelector('.emby-tab-button:not(.emby-tab-button-active)')
                : document.querySelector('.skinHeader .emby-tab-button:not(.emby-tab-button-active)');

            const trackBg = headerSlider ? window.getComputedStyle(headerSlider).backgroundColor : '';
            const activeBg = headerActiveBtn ? window.getComputedStyle(headerActiveBtn).backgroundColor : '';
            const activeColor = headerActiveBtn ? window.getComputedStyle(headerActiveBtn).color : '';
            const inactiveColor = headerInactiveBtn ? window.getComputedStyle(headerInactiveBtn).color : '';

            subTabsWrapper = document.createElement('div');
            subTabsWrapper.id = 'dynamicSubTabs';
            subTabsWrapper.className = 'subTabsNativeBar';

            if (trackBg && trackBg !== 'rgba(0, 0, 0, 0)' && trackBg !== 'transparent') {
                subTabsWrapper.style.setProperty('background-color', trackBg, 'important');
            }

            const slider = document.createElement('div');
            slider.className = 'emby-tabs-slider';

            for (let ii = 0; ii < subTabs.length; ii++) {
                const subTab = subTabs[ii];
                const isCurrent = subTab.page === currentPageName;

                const btn = document.createElement('button');
                btn.type = 'button';
                btn.setAttribute('is', 'emby-button');
                btn.className = 'emby-tab-button';

                if (isCurrent) {
                    btn.classList.add('emby-tab-button-active');
                    if (activeBg && activeBg !== 'rgba(0, 0, 0, 0)') {
                        btn.style.setProperty('background-color', activeBg, 'important');
                    }
                    if (activeColor) {
                        btn.style.setProperty('color', activeColor, 'important');
                    }
                } else if (inactiveColor) {
                    btn.style.setProperty('color', inactiveColor, 'important');
                }

                const foreground = document.createElement('div');
                foreground.className = 'emby-button-foreground';
                foreground.textContent = subTab.name;
                btn.appendChild(foreground);

                btn.addEventListener('click', function () {
                    if (!isCurrent) {
                        console.log(`Page requested: ${ii} - '${subTab.page}' - '${subTab.name}'`);
                        appRouter.show(getTabUrlFn(subTab.page));
                    }
                });

                slider.appendChild(btn);
            }

            subTabsWrapper.appendChild(slider);
            contentPrimary.insertBefore(subTabsWrapper, contentPrimary.firstChild);

            if (view._subTabResizeObserver) {
                view._subTabResizeObserver.disconnect();
            }
            if (view._subTabResizeHandler) {
                window.removeEventListener('resize', view._subTabResizeHandler);
            }

            const scheduleAlign = () => {
                requestAnimationFrame(() => {
                    requestAnimationFrame(() => alignSubTabsToHeader(view));
                });
            };

            if (typeof ResizeObserver !== 'undefined') {
                const observer = new ResizeObserver(scheduleAlign);
                if (headerSlider) {
                    observer.observe(headerSlider);
                }
                observer.observe(contentPrimary);
                view._subTabResizeObserver = observer;
            }

            view._subTabResizeHandler = scheduleAlign;
            window.addEventListener('resize', scheduleAlign);

            scheduleAlign();
        }

        /**
         * Injects Statistics2026 Tabulator and main CSS stylesheets into `document.head` if not already present.
         * @returns {void}
         */
        (function injectStyleSheets() {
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

            const STYLE_ID = 'statistics2026-stylesheet';
            if (!document.getElementById(STYLE_ID)) {
                const link = document.createElement('link');

                link.id = STYLE_ID;
                link.rel = 'stylesheet';
                link.type = 'text/css';
                link.href = ApiClient.getUrl('web/configurationpage', {
                    name: 'Statistics2026_Resources_style.css',
                    v: '2'
                });

                document.head.appendChild(link);
            }
        })();

        /**
         * Adds a synchronized top horizontal scrollbar to a Tabulator table container when needed.
         *
         * @param {HTMLElement} container - Tabulator table container element.
         * @param {any} table - Tabulator table instance.
         * @returns {void}
         */
        function attachTopScrollbar(container, table) {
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

            table.on('renderComplete', syncWidth);
            table.on('columnResized', syncWidth);
            window.addEventListener('resize', syncWidth);
        }

        /**
         * Updates or inserts a table state entry in `TableInfoEntries` and persists the user config.
         *
         * @param {string} baseId - Table identifier matching `TableId`.
         * @param {Record<string, any>} updates - Partial state fields to merge (such as `SortBy`, `SortOrder`, or `PageSize`).
         * @returns {void}
         */
        function saveTableSortEntry(baseId, updates) {
            getUserPluginConfig().then(function (config) {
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
                updateUserPluginConfiguration(config);
            });
        }


        /**
         * Extracts saved Tabulator pagination size and initial sort options for a table from plugin config.
         *
         * @param {Record<string, any> | null | undefined} config - User plugin configuration object.
         * @param {string} baseId - Table identifier matching `TableId`.
         * @returns {{paginationSize?: number, initialSort?: Array<{column: string, dir: 'asc'|'desc'}>, columnOrder?: Array<string>}} Saved options.
         */
        function getSavedTabulatorOptions(config, baseId) {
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
         * Any new or toggle-enabled columns not in savedOrder are appended in their default order,
         * and any stale saved field names are ignored.
         *
         * @param {Array<Record<string, any>>} colDefs
         * @param {Array<string> | null | undefined} savedOrder
         * @returns {Array<Record<string, any>>}
         */
        function applySavedColumnOrder(colDefs, savedOrder) {
            if (!Array.isArray(colDefs) || !Array.isArray(savedOrder) || savedOrder.length === 0) {
                return colDefs;
            }

            const byField = new Map();
            const withoutField = [];

            colDefs.forEach(function (col) {
                if (col && col.field) {
                    byField.set(col.field, col);
                } else {
                    withoutField.push(col);
                }
            });

            const ordered = [];
            savedOrder.forEach(function (field) {
                if (byField.has(field)) {
                    ordered.push(byField.get(field));
                    byField.delete(field);
                }
            });

            // Append any columns added later or currently enabled that weren't in savedOrder
            byField.forEach(function (col) {
                ordered.push(col);
            });

            return ordered.concat(withoutField);
        }

        /**
         * Creates and configures a remote-paginated, remote-sorted, remote-filtered Tabulator table.
         *
         * @param {HTMLElement|Document} view - Root view container element.
         * @param {string} baseId - Prefix ID used to locate `#${baseId}_table` and persist table state.
         * @param {string} endpoint - Backend API endpoint path queried for table rows.
         * @param {Array<Record<string, any>>} columns - Tabulator column definition objects.
         * @param {((reqParams: any) => Record<string, any>) | null} [getExtraParamsFn] - Optional callback `(reqParams) => Object` adding extra query parameters.
         * @param {Record<string, any>} [customOptions] - Optional Tabulator options overriding defaults.
         * @returns {any} Created Tabulator instance, or `null` if the target container is not found.
         */
        function loadTabulatorTable(view, baseId, endpoint, columns, getExtraParamsFn, customOptions) {
            const selector = `#${baseId}_table`;
            const container = /** @type {HTMLElement | null} */ (view.querySelector(selector));
            if (!container) {
                console.error(`loadTabulatorTable: Could not find container '${selector}' in view`, view);
                return null;
            }

            /** @type {any} */
            let table = null;
            let isInitialLoad = true;
            let isTableBuilt = false;
            let isApplyingSavedState = false;
            /** @type {Array<string> | null} */
            let pendingColumnOrder = null;
            /** @type {{paginationSize?: number, initialSort?: Array<{column: string, dir: 'asc'|'desc'}>, columnOrder?: Array<string>} | null} */
            let pendingSavedState = null;

            function applyPendingColumnOrder() {
                if (!table || !isTableBuilt || !Array.isArray(pendingColumnOrder) || pendingColumnOrder.length === 0) {
                    return;
                }

                const orderToApply = pendingColumnOrder;
                pendingColumnOrder = null;

                isApplyingSavedState = true;
                try {
                    const reorderedCols = applySavedColumnOrder(columns, orderToApply);
                    table.setColumns(reorderedCols);
                } finally {
                    isApplyingSavedState = false;
                }
            }

            const configPromise = getUserPluginConfig().then(function (config) {
                return getSavedTabulatorOptions(config, baseId);
            }).catch(function () {
                return /** @type {{paginationSize?: number, initialSort?: Array<{column: string, dir: 'asc'|'desc'}>, columnOrder?: Array<string>}} */ ({});
            });

            const defaultOptions = {
                ajaxURL: endpoint,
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
                columns: columns,
                /**
                 * @param {string} url
                 * @param {any} config
                 * @param {any} reqParams
                 */
                ajaxRequestFunc: async function (url, config, reqParams) {
                    let effectivePageSize = reqParams.size;
                    let effectiveSort = reqParams.sort;

                    // On the very first load, fetch saved config before querying the server
                    if (isInitialLoad) {
                        isInitialLoad = false;
                        const saved = await configPromise;

                        const savedOrder = saved.columnOrder;
                        if (Array.isArray(savedOrder) && savedOrder.length > 0) {
                            pendingColumnOrder = savedOrder;
                            applyPendingColumnOrder();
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

                        // Queue UI indicator update until AFTER this data load completes
                        if (saved.paginationSize || (saved.initialSort && saved.initialSort.length > 0)) {
                            pendingSavedState = saved;
                        }
                    }

                    /** @type {Record<string, any>} */
                    const queryParams = {
                        StartIndex: (reqParams.page - 1) * effectivePageSize,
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

                    if (getExtraParamsFn !== undefined && typeof getExtraParamsFn === 'function') {
                        Object.assign(queryParams, getExtraParamsFn(reqParams));
                    }

                    const apiUrl = ApiClient.getUrl(endpoint, queryParams);
                    const response = await ApiClient.getJSON(apiUrl);

                    const items = Array.isArray(response) ? response : (response.Items || []);
                    const totalCount = Array.isArray(response) ? response.length : (response.TotalRecordCount || 0);

                    return {
                        last_page: Math.max(1, Math.ceil(totalCount / effectivePageSize)),
                        data: items
                    };
                }

            };

            table = new Tabulator(container, Object.assign({}, defaultOptions, customOptions || {}));

            table.on('tableBuilt', function () {
                isTableBuilt = true;
                attachTopScrollbar(container, table);
                applyPendingColumnOrder();
            });

            // Sync Tabulator's UI sort arrow & page size dropdown after the initial request finishes
            table.on('dataLoaded', function () {
                if (!pendingSavedState) {
                    return;
                }
                const saved = pendingSavedState;
                pendingSavedState = null;

                isApplyingSavedState = true;
                try {
                    if (saved.paginationSize && table.getPageSize() !== saved.paginationSize) {
                        table.setPageSize(saved.paginationSize);
                    }
                    if (saved.initialSort && saved.initialSort.length > 0) {
                        table.setSort(saved.initialSort[0].column, saved.initialSort[0].dir);
                    }
                } finally {
                    isApplyingSavedState = false;
                }
            });

            /** @param {Array<any>} sorters */
            table.on('dataSorting', function (sorters) {
                if (isApplyingSavedState) {
                    return;
                }
                if (sorters && sorters.length > 0) {
                    saveTableSortEntry(baseId, {
                        SortBy: sorters[0].field,
                        SortOrder: sorters[0].dir === 'desc' ? 'Descending' : 'Ascending'
                    });
                }
            });

            /** @param {number} pageSize */
            table.on('pageSizeChanged', function (pageSize) {
                if (isApplyingSavedState) {
                    return;
                }
                saveTableSortEntry(baseId, {
                    PageSize: pageSize
                });
            });


            table.on('columnMoved', function (column) {
                if (isApplyingSavedState) {
                    return;
                }

                const currentOrder = table.getColumns()
                    .map(function (/** @type {any} */ col) {
                        return col.getField();
                    })
                    .filter(function (/** @type {any} */ field) {
                        return Boolean(field);
                    });

                saveTableSortEntry(baseId, {
                    ColumnOrder: currentOrder
                });
            });

            return table;
        }

        /**
         * Polls Emby scheduled tasks for matching keys or names, updates UI targets, and reports running state.
         *
         * @async
         * @param {HTMLElement|Document} view - Root view container element.
         * @param {Array<string>} taskKeys - Task keys or names to monitor.
         * @param {Array<{buttonId?: string, statusId?: string}>} uiTargets - UI elements to update with task state.
         * @returns {Promise<boolean>} True if at least one matching task is running or cancelling.
         */
        async function checkTaskStatus(view, taskKeys, uiTargets) {
            try {
                const tasks = await ApiClient.getJSON(ApiClient.getUrl('ScheduledTasks'));

                // Find all matching tasks from the provided taskKeys list
                const matchedTasks = tasks.filter(
                    (/** @type {any} */ task) => taskKeys.includes(task.Key) || taskKeys.includes(task.Name)
                );

                // Check if any of the matched tasks are actively running or cancelling
                /** @type {any} */
                let activeTask = null;
                for (let ii = 0; ii < taskKeys.length; ii++) {
                    const key = taskKeys[ii];
                    const match = matchedTasks.find(
                        (/** @type {any} */ task) => (task.Key === key || task.Name === key) &&
                            (task.State === 'Running' || task.State === 'Cancelling')
                    );

                    if (match) {
                        activeTask = match;
                        break; // Stop checking once the first running task is found
                    }
                }

                const isRunning = Boolean(activeTask);

                updateTaskUI(view, isRunning, activeTask, uiTargets);
                return isRunning;
            } catch (err) {
                console.error('Error polling scheduled task statuses:', err);
                return false;
            }
        }

        /**
         * Updates action button disabled states and status text elements based on task execution state.
         *
         * @param {HTMLElement|Document} view - Root view container element.
         * @param {boolean} isRunning - Whether an active task is currently running.
         * @param {Record<string, any> | null} activeTask - Active scheduled task object, if running.
         * @param {Array<{buttonId?: string, statusId?: string}>} [uiTargets=[]] - Target button and status IDs.
         * @returns {void}
         */
        function updateTaskUI(view, isRunning, activeTask, uiTargets = []) {
            uiTargets.forEach(function (target) {
                const actionBtn = /** @type {HTMLButtonElement | null} */ (target.buttonId ? view.querySelector(`#${target.buttonId}`) : null);
                const statusText = /** @type {HTMLElement | null} */ (target.statusId ? view.querySelector(`#${target.statusId}`) : null);

                if (actionBtn) {
                    actionBtn.disabled = isRunning;
                }

                if (statusText) {
                    if (isRunning && activeTask) {
                        const progress = activeTask.CurrentProgressPercentage != null
                            ? ` (${Math.round(activeTask.CurrentProgressPercentage)}%)`
                            : '';
                        statusText.textContent = `Task '${activeTask.Name}' is running${progress}...`;
                    } else {
                        statusText.textContent = '';
                    }
                }
            });
        }

        /**
         * Interval ID for periodic scheduled task polling.
         * @type {ReturnType<typeof setInterval> | null}
         */
        let taskPollTimer = null;

        /**
         * Starts interval polling for scheduled task status updates after stopping any prior timer.
         *
         * @param {HTMLElement|Document} view - Root view container element.
         * @param {{ taskKeys?: Array<string>, uiTargets?: Array<{buttonId?: string, statusId?: string}>, pollIntervalMs?: number }} [options] - Polling configuration options.
         * @returns {void}
         */
        function startTaskPolling(view, options) {
            const {
                taskKeys = [],
                uiTargets = [],
                pollIntervalMs = 5000
            } = options || {};

            stopTaskPolling();
            checkTaskStatus(view, taskKeys, uiTargets);
            taskPollTimer = setInterval(
                () => checkTaskStatus(view, taskKeys, uiTargets),
                pollIntervalMs
            );
        }

        /**
         * Stops any active scheduled task polling interval.
         *
         * @returns {void}
         */
        function stopTaskPolling() {
            if (taskPollTimer !== null) {
                clearInterval(taskPollTimer);
                taskPollTimer = null;
            }
        }


        return {
            pluginId,
            CheckForValidConfig,
            LoadTVProgress,
            LoadUserMovieSummaryStats,
            LoadUserTVSummaryStats,
            LoadUserSummaryStats,
            getSummaryInfo,
            insertGetLastRunInfo,
            insertSystemStatus,
            initCollapsibleTable,
            loadUsers,
            setAdminPagesSelectedUserId,
            getAdminPagesSelectedUserId,
            showInfo,
            showInfoEx,
            getUserPluginConfig,
            updateUserPluginConfiguration,
            isDebugLoggingEnabled,
            showDiagnosticInfo,
            showDebugInfo,
            initTabSystem,
            loadTabulatorTable,
            getMediaTabulatorColumns,
            createTextTooltip,
            formatHtmlWithImages,
            updateTaskUI,
            startTaskPolling,
            stopTaskPolling
        };
    }
)
