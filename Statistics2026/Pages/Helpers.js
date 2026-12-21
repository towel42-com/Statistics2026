define([
    'mainTabsManager',
    'dialogHelper',
    'toast',
    'prompt',
    'appRouter',
    'emby-button',
    'emby-tabs',
    'emby-checkbox'
],
    function (mainTabsManager, dialogHelper, toast, prompt, appRouter) {
        'use strict';

        /**
         * Unique plugin identifier for the Statistics2026 Emby plugin.
         * @type {string}
         */
        const pluginId = '23ADB024-F759-438F-B9A7-D5912A75596C';

        let PluginVersion = null;

        /**
         * Sends a GET request to retrieve JSON data from the specified URL.
         *
         * @async
         * @param {string} url_to_get - Target URL for the GET request.
         * @param {{ signal?: AbortSignal }} [options={}] - Optional request configuration.
         * @returns {Promise<*>} Parsed JSON response from the endpoint.
         */
        async function getStatistics2026Data(url_to_get, options = {}) {
            console.log('getStatistics2026Data Url = ' + url_to_get);
            return ApiClient.ajax({
                type: 'GET',
                url: url_to_get,
                dataType: 'json',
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
            const url = ApiClient.getUrl('/Statistics2026/get_user_config');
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
            const url = ApiClient.getUrl('/Statistics2026/set_user_config');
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
            const urlText = '/Statistics2026/database_status';
            const url = ApiClient.getUrl(urlText);

            let response = await ApiClient.getJSON(url).catch(error => {
                const errorMessage = `'${error}' - '${urlText}'`;
                console.error('database_status failed:', errorMessage);
                showInfo('Problem connecting to back end', errorMessage, false);
                return null;
            });

            if (!response) {
                return false;
            }

            if (response.DBIsRunning && response.DBStateOK) {
                toast('Statistical analysis is currently running on the server.  Information may be out of date and will likely take longer to return.');
                return true;
            }

            if (!response.DBStateOK) {
                let errorMessage = '';
                /** @type {any} */
                let systemStatusObj = null;

                systemStatusObj = await getSystemStatusAsync().catch(error => {
                    errorMessage = `'${error}'`;
                    console.error('getSystemStatus failed:', errorMessage);
                    return null;
                });

                let message = `<div>${response.DBStateMessage}</div>`;

                if (systemStatusObj != null) {
                    if (systemStatusObj.html != '' && systemStatusObj.html !== undefined) {
                        message += systemStatusObj.html;
                    }

                    if (systemStatusObj.error != '' && systemStatusObj.error !== undefined) {
                        errorMessage = systemStatusObj.error;
                    }
                }

                if (errorMessage != '' && errorMessage !== undefined) {
                    message += errorMessage;
                }

                const title = 'Incomplete or Missing Database';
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
                const url = ApiClient.getUrl('/System/Configuration');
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

            const titleEl = view.querySelector('#UserTitle');
            if (titleEl) {
                titleEl.innerHTML = 'User Statistics for: ' + userName;
            }

            const generalStatsEl = /** @type {HTMLElement | null} */ (view.querySelector('#generalStats'));
            if (generalStatsEl) {
                generalStatsEl.innerHTML = '';
            }

            /** @type {Array<Promise<any>>} */
            var pendingPromises = [];

            var generalStats = '';
            generalStats += getSummaryInfo(view, 'total_time_watched', { user: userName, parameters: '?episodes=all', promises: pendingPromises });
            generalStats += getSummaryInfo(view, 'total_watchable_time', { user: userName, parameters: '?episodes=all', promises: pendingPromises });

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

            const titleEl = view.querySelector('#UserTitle');
            if (titleEl) {
                titleEl.innerHTML = 'Movie Summary Statistics for: ' + userName;
            }

            const movieStatsEl = /** @type {HTMLElement | null} */ (view.querySelector('#movieStats'));
            if (movieStatsEl) {
                movieStatsEl.innerHTML = '';
            }

            /** @type {Array<Promise<any>>} */
            var pendingPromises = [];

            var movieStats = '';
            movieStats += getSummaryInfo(view, 'total_movie_count', { user: userName, promises: pendingPromises });
            movieStats += getSummaryInfo(view, 'total_movies_watched', { user: userName, promises: pendingPromises });
            movieStats += getSummaryInfo(view, 'movie_favorite_years', { user: userName, promises: pendingPromises });
            movieStats += getSummaryInfo(view, 'movie_favorite_genres', { user: userName, promises: pendingPromises });
            movieStats += getSummaryInfo(view, 'total_time_watched', { user: userName, parameters: '?episodes=false', promises: pendingPromises, div: 'total_movie_time_watched' });
            movieStats += getSummaryInfo(view, 'total_watchable_time', { user: userName, parameters: '?episodes=false', promises: pendingPromises, div: 'total_movie_watchable_time' });

            if (movieStatsEl) {
                movieStatsEl.innerHTML = movieStats;
            }

            const movieMostWatchedEl = /** @type {HTMLElement | null} */ (view.querySelector('#movieMostWatchedStats'));
            if (movieMostWatchedEl) {
                movieMostWatchedEl.innerHTML = '';
            }

            var movieMostWatchedStats = '';
            movieMostWatchedStats += getSummaryInfo(view, 'last_seen', { user: userName, parameters: '?episodes=false', promises: pendingPromises, div: 'last_seen_movies' });
            movieMostWatchedStats += getSummaryInfo(view, 'most_watched_movies', { user: userName, promises: pendingPromises });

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

            const titleEl = view.querySelector('#UserTitle');
            if (titleEl) {
                titleEl.innerHTML = 'TV Summary Statistics for: ' + userName;
            }

            const showStatsEl = /** @type {HTMLElement | null} */ (view.querySelector('#showStats'));
            if (showStatsEl) {
                showStatsEl.innerHTML = '';
            }

            /** @type {Array<Promise<any>>} */
            var pendingPromises = [];

            var showStats = '';
            showStats += getSummaryInfo(view, 'total_tv_count', { user: userName, promises: pendingPromises });
            showStats += getSummaryInfo(view, 'total_tv_watched', { user: userName, promises: pendingPromises });
            showStats += getSummaryInfo(view, 'total_series_finished', { user: userName, promises: pendingPromises });
            showStats += getSummaryInfo(view, 'tv_favorite_genres', { user: userName, promises: pendingPromises });
            showStats += getSummaryInfo(view, 'total_time_watched', { user: userName, parameters: '?episodes=true', promises: pendingPromises, div: 'total_episode_time_watched' });
            showStats += getSummaryInfo(view, 'total_watchable_time', { user: userName, parameters: '?episodes=true', promises: pendingPromises, div: 'total_episode_watchable_time' });

            if (showStatsEl) {
                showStatsEl.innerHTML = showStats;
            }

            const seriesMostWatchedEl = /** @type {HTMLElement | null} */ (view.querySelector('#seriesMostWatchedStats'));
            if (seriesMostWatchedEl) {
                seriesMostWatchedEl.innerHTML = '';
            }

            var seriesMostWatchedStats = '';
            seriesMostWatchedStats += getSummaryInfo(view, 'last_seen', { user: userName, parameters: '?episodes=true', promises: pendingPromises, div: 'last_seen_tv' });
            seriesMostWatchedStats += getSummaryInfo(view, 'most_watched_shows', { user: userName, promises: pendingPromises });

            if (seriesMostWatchedEl) {
                seriesMostWatchedEl.innerHTML = seriesMostWatchedStats;
            }

            Promise.allSettled(pendingPromises).finally(() => {
                hideLoadingFunc();
            });
        }

        /**
         * Requests system status details from the Statistics2026 backend.
         *
         * @async
         * @returns {Promise<Record<string, any>>} System status response object.
         */
        async function getSystemStatusAsync() {
            let urlText = `/Statistics2026/get_system_status`;
            console.info(`get_system_status - '${urlText}'`);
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
            let errorMessage = '';
            /** @type {any} */
            let systemStatusObj = null;

            systemStatusObj = await getSystemStatusAsync().catch(error => {
                errorMessage = `'${error}'`;
                console.error('getSystemStatus failed:', errorMessage);
                return null;
            });

            let message = '';

            if (systemStatusObj != null) {
                if (systemStatusObj.html != '' && systemStatusObj.html !== undefined) {
                    message += systemStatusObj.html;
                }

                if (systemStatusObj.error != '' && systemStatusObj.error !== undefined) {
                    errorMessage = systemStatusObj.error;
                }
            }

            if (errorMessage != '' && errorMessage !== undefined) {
                message += errorMessage;
            }

            const targetEl = view.querySelector('#' + div);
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
            console.info(`last_run_info - '${urlText}'`);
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
                var item = /** @type {HTMLElement | null} */ (view.querySelector('#' + div));
                if (!item) {
                    return;
                }

                const targetItem = item;

                if (config.showLastRunInfo) {
                    targetItem.style.display = '';
                    getLastRunInfo(whichRuns).then(response => {
                        targetItem.innerHTML = response.html;
                    }).catch(error => {
                        var errorMessage = `'${error}' - '${div}' - '${whichRuns.join(',')}'`;
                        console.error('insertGetLastRunInfo failed:', errorMessage);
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
        function getSummaryInfo(view, whichSummary, { user = '', parameters = '', div = '', promises = null } = {}) {
            var urlText = '/Statistics2026/' + whichSummary;
            if (user != '' && user !== undefined) {
                urlText += '/' + user;
            }
            urlText += parameters;
            console.info(`getSummaryInfo - '${urlText}'`);
            var url = ApiClient.getUrl(urlText);

            if (div == '') {
                div = whichSummary;
            }

            var requestPromise = ApiClient.getJSON(url).then(response => {
                const targetDiv = view.querySelector('#' + div);
                if (targetDiv) {
                    targetDiv.innerHTML = response.html;
                }

                if (Array.isArray(response.dynamicButtons)) {
                    response.dynamicButtons.forEach((/** @type {any} */ btn) => {
                        const btnEl = view.querySelector('#' + btn.id);
                        if (btnEl) {
                            btnEl.addEventListener('click',
                                function () {
                                    showInfo(btn.title, btn.info, true);
                                });
                        }
                    });
                }

                injectImageProxy(div, view);
            }).catch(error => {
                var errorMessage = `'${error}' - '${div}' - '${urlText}'`;
                console.error('getSummaryInfo failed:', errorMessage);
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
                // Supports passing either 'myDivId', '#myDivId', or '.myClass'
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
        let adminPagesSelectedUserId = sessionStorage.getItem('Statistics2026_AdminPages_SelectedUserId');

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
                load_status.innerHTML = 'Sorting Data...';
                load_status.style.display = '';
            }

            await new Promise(r => requestAnimationFrame(() => setTimeout(r, 0)));

            var tableId = baseId + '_table';
            const table = /** @type {HTMLTableElement | null} */ (document.getElementById(tableId));
            const tbody = table ? table.querySelector('tbody') : null;
            if (!table || !tbody) {
                if (load_status !== undefined && load_status != null) {
                    load_status.style.display = 'none';
                }
                hideLoadingFunc();
                return;
            }

            const rows = Array.from(tbody.querySelectorAll('tr'));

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

            const headers = table.querySelectorAll('th');
            headers.forEach(th => th.classList.remove('asc', 'desc'));
            if (headers[columnIndex]) {
                headers[columnIndex].classList.add(currentDirection);
            }

            getUserPluginConfig().then(function (config) {
                const targetHeader = headers[columnIndex];
                let columnName = targetHeader ? targetHeader.getAttribute('data-column') : null;
                const resolvedColumnName = columnName || '';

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
                        const numA = parseFloat(cellA.replace(/[^0-9.-]+/g, ''));
                        const numB = parseFloat(cellB.replace(/[^0-9.-]+/g, ''));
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

                tbody.innerHTML = '';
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
            if (container.getAttribute('data-is-clickable') !== 'true')
                return;

            if (container.dataset.listenerAttached === 'true')
                return;

            container.dataset.listenerAttached = 'true';

            const thead = /** @type {HTMLElement | null} */ (container.querySelector(`table thead`));
            if (thead) {
                const width = thead.getBoundingClientRect().width;
                container.style.minWidth = `${width}px`;
                thead.style.display = 'none';
            }

            container.addEventListener('click', (event) => {
                const target = /** @type {Element | null} */ (event.target);
                if (!target) {
                    return;
                }

                const clickableMetric = target.closest('.is-clickable');
                if (clickableMetric) {
                    event.stopPropagation();
                    console.log('Emby Metric Clicked:', (clickableMetric.textContent || '').trim());
                    return;
                }

                const mainRow = target.closest('.clickable-row');
                if (!mainRow)
                    return;

                let detailRow = mainRow.nextElementSibling;
                while (detailRow && !detailRow.classList.contains('detail-row')) {
                    detailRow = detailRow.nextElementSibling;
                }

                if (detailRow) {
                    mainRow.classList.toggle('open');
                    detailRow.classList.toggle('show');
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
         * Horizontally centers `#dynamicSubTabs` against the parent top navigation tab container.
         *
         * @param {HTMLElement|Document} [view] - Root view container element; defaults to `document`.
         * @returns {void}
         */
        function alignSubTabsToHeader(view) {
            const root = (view && typeof view.querySelector === 'function') ? view : document;
            const subTabsWrapper = /** @type {HTMLElement | null} */ (root.querySelector('#dynamicSubTabs'));
            const contentPrimary = /** @type {HTMLElement | null} */ (root.querySelector('.content-primary'));

            const allHeaderTabs = document.querySelectorAll('.skinHeader .emby-tabs');
            /** @type {HTMLElement | null} */
            let activeHeaderTabs = null;
            for (let ii = 0; ii < allHeaderTabs.length; ii++) {
                const tabsEl = /** @type {HTMLElement} */ (allHeaderTabs[ii]);
                if (tabsEl.offsetParent !== null) {
                    activeHeaderTabs = tabsEl;
                    break;
                }
            }

            if (!subTabsWrapper || !contentPrimary || !activeHeaderTabs || !subTabsWrapper.isConnected) {
                return;
            }

            subTabsWrapper.style.setProperty('margin-left', '0px', 'important');

            const headerTabsRect = activeHeaderTabs.getBoundingClientRect();
            const containerRect = contentPrimary.getBoundingClientRect();
            const subBarWidth = subTabsWrapper.getBoundingClientRect().width;

            if (containerRect.width === 0 || headerTabsRect.width === 0) {
                return;
            }

            // Find the center point of the parent tab bar relative to .content-primary
            const headerCenterRelative = (headerTabsRect.left - containerRect.left) + (headerTabsRect.width / 2);

            // Shift left by half the sub-tab bar's width to align centers
            let offsetLeft = headerCenterRelative - (subBarWidth / 2);

            // Clamp so the sub-tabs never overflow the left or right bounds of .content-primary
            const maxOffset = Math.max(0, containerRect.width - subBarWidth);
            offsetLeft = Math.max(0, Math.min(offsetLeft, maxOffset));

            subTabsWrapper.style.setProperty('margin-left', `${Math.round(offsetLeft)}px`, 'important');
            subTabsWrapper.style.setProperty('margin-right', 'auto', 'important');
        }

        /**
          * Maps a page name to a configuration page href.
         *
         * @param {string} pageName - The name of the configuration page.
         * @returns {Promise<string>} Normalized href with userId and version parameters.
         */
        async function getConfigurationPage(pageName) {
           let href = `configurationpage?name=${pageName}`;

            if (pageName.includes('UserPages')) {
                const userId = ApiClient.getCurrentUserId();
                href += `&userId=${userId}`;
            }

            if (!PluginVersion) {
                const config = await ApiClient.getPluginConfiguration(pluginId);
                PluginVersion = config.Version;
            }

            href += `&v=${PluginVersion}`;
            return href;
        }


        /**
            * Maps a tab hierarchy definition into `{ href, name }` items for `mainTabsManager`.
            *
            * @param {Array<Record<string, any>>} hierarchy - Top-level tab group definitions.
            * @returns {Promise<Array<{href: string, name: string}>>} Normalized top-level tab descriptors.
            */
        async function getTabsForHierarchy(hierarchy) {
            return Promise.all(
                hierarchy.map(async function (group) {
                    const href = await getConfigurationPage(group.page);
                    return {
                        href: href,
                        name: group.name
                    };
                })
            );
        }
        /**
         * Initializes top-level tabs and dynamic sub-tabs for a Statistics2026 view and keeps alignment synced.
         *
         * @param {HTMLElement & { _subTabResizeObserver?: ResizeObserver, _subTabResizeHandler?: () => void }} view - View element containing `.content-primary`.
         * @param {() => Array<Record<string, any>>} hierarchyFn - Factory returning an array of tab group objects (`{ name, page, subTabs }`).
         * @returns {Promise}
         */
        async function initTabSystem(view, hierarchyFn) {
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


            const tabs = await getTabsForHierarchy(hierarchy);
            mainTabsManager.setTabs(view, activeGroupIndex, function () { return tabs; });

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

                btn.addEventListener('click', async function () {
                    if (!isCurrent) {
                        console.log(`Page requested: ${ii} - '${subTab.page}' - '${subTab.name}'`);
                        const href = await getConfigurationPage(subTab.page);
                        appRouter.show(href);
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
         * Injects the main Statistics2026 CSS stylesheet into `document.head` if not already present.
         * @returns {void}
         */
        const StyleSheetID = 'statistics2026-stylesheet';
        (function injectStyleSheets() {
            if (!document.getElementById(StyleSheetID)) {
                const link = document.createElement('link');

                link.id = StyleSheetID;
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
            updateTaskUI,
            startTaskPolling,
            stopTaskPolling,
            StyleSheetID
        };
    }
);
