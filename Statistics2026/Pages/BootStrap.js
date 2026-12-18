/**
 * Generic bootstrapper for all plugin pages. Resolves the target HTML and JS files
 * from the active Emby configuration page `name` parameter, loads fresh HTML via
 * AssetService, and instantiates the target page controller while replaying
 * `viewbeforeshow` and `viewshow` events if they fired during async loading.
 */
define(['connectionManager'], function (connectionManager) {
    'use strict';

    /**
     * Converts a registered Emby page name (e.g., `'Statistics2026_Pages_AdminPages_System_SystemSummary'`)
     * into a project-relative folder path without extension (e.g., `'Pages/AdminPages/System/SystemSummary'`).
     *
     * @param {string} pageName - The Emby configuration page name.
     * @returns {string} Project-relative path without extension.
     */
    function resolveAssetBasePath(pageName) {
        const prefix = 'Statistics2026_';
        const trimmed = pageName.startsWith(prefix) ? pageName.slice(prefix.length) : pageName;
        return trimmed.replace(/_/g, '/');
    }

    /**
     * Extracts the active page name from route params, `view` data attributes,
     * or anywhere in `window.location.href` (supporting both hash and pushState URLs).
     *
     * @param {HTMLElement} view - The Emby page view element.
     * @param {Record<string, any>} [params] - Route parameters provided by Emby's ViewManager.
     * @returns {string} The active configuration page name, or an empty string if unavailable.
     */
    function getActivePageName(view, params) {
        if (params && typeof params.name === 'string' && params.name.length > 0) {
            return params.name;
        }

        const viewUrl = view.getAttribute('data-url') || '';
        const viewMatch = viewUrl.match(/[?&]name=([^&#]+)/);
        if (viewMatch && viewMatch[1]) {
            return decodeURIComponent(viewMatch[1]);
        }

        const hrefMatch = window.location.href.match(/[?&]name=([^&#]+)/);
        if (hrefMatch && hrefMatch[1]) {
            return decodeURIComponent(hrefMatch[1]);
        }

        return '';
    }

    /**
     * Synchronous controller constructor required by Emby's ViewManager.
     *
     * @param {HTMLElement} view - The Emby page view element.
     * @param {Record<string, any>} params - Route parameters passed by Emby's ViewManager.
     * @returns {void}
     */
    function BootStrapController(view, params) {
        /** @type {boolean} */
        let isInitialized = false;

        /**
         * Fetches the target HTML and JS controller for the resolved page name
         * and injects the content into the active view without disturbing Emby's
         * `scrollSlider` / `.content-primary` wrapper classes.
         *
         * @param {Record<string, any>} [routeParams] - Route parameters for the navigation.
         * @param {CustomEvent | null} [initialBeforeShow] - Captured `viewbeforeshow` event if already fired.
         * @param {CustomEvent | null} [initialShow] - Captured `viewshow` event if already fired.
         * @returns {Promise<void>} Resolves once the HTML and controller are initialized.
         */
        async function loadTargetPage(routeParams, initialBeforeShow, initialShow) {
            if (isInitialized) {
                return;
            }

            const pageName = getActivePageName(view, routeParams);
            if (!pageName) {
                return;
            }

            isInitialized = true;

            const basePath = resolveAssetBasePath(pageName);
            const htmlPath = `${basePath}.html`;
            const scriptPath = `${basePath}.js`;

            /** @type {CustomEvent | null} */
            let beforeShowEvent = initialBeforeShow || null;

            /** @type {CustomEvent | null} */
            let showEvent = initialShow || null;

            /**
             * Captures `viewbeforeshow` if it fires while HTML/JS are downloading.
             *
             * @param {Event} ev - The incoming view lifecycle event.
             * @returns {void}
             */
            const captureBeforeShow = function (ev) {
                beforeShowEvent = /** @type {CustomEvent} */ (ev);
            };

            /**
             * Captures `viewshow` if it fires while HTML/JS are downloading.
             *
             * @param {Event} ev - The incoming view lifecycle event.
             * @returns {void}
             */
            const captureShow = function (ev) {
                showEvent = /** @type {CustomEvent} */ (ev);
            };

            view.addEventListener('viewbeforeshow', captureBeforeShow, { once: true });
            view.addEventListener('viewshow', captureShow, { once: true });

            const apiClient = connectionManager.currentApiClient();
            const htmlUrl = apiClient.getUrl('Statistics2026/Asset', { file: htmlPath });
            const scriptUrl = apiClient.getUrl('Statistics2026/Asset', { file: scriptPath });

            try {
                const response = await fetch(htmlUrl);
                if (!response.ok) {
                    console.error(`[BootStrap] Failed to load page HTML (${response.status}): ${htmlPath}`);
                    return;
                }

                const rawHtml = await response.text();
                const parsed = new DOMParser().parseFromString(rawHtml, 'text/html');
                const sourcePage = parsed.querySelector('[data-role="page"]');

                if (sourcePage) {
                    if (sourcePage.id) {
                        view.id = sourcePage.id;
                    }
                    sourcePage.classList.forEach(function (cls) {
                        view.classList.add(cls);
                    });

                    const targetPrimary = view.querySelector('.content-primary');
                    const sourcePrimary = sourcePage.querySelector('.content-primary');

                    if (targetPrimary && sourcePrimary) {
                        sourcePrimary.classList.forEach(function (cls) {
                            targetPrimary.classList.add(cls);
                        });
                        targetPrimary.innerHTML = sourcePrimary.innerHTML;
                    } else {
                        view.innerHTML = sourcePage.innerHTML;
                    }
                } else {
                    view.innerHTML = rawHtml;
                }
            } catch (err) {
                console.error(`[BootStrap] Error fetching page HTML for ${htmlPath}:`, err);
                return;
            }

            require([scriptUrl], function (Controller) {
                view.removeEventListener('viewbeforeshow', captureBeforeShow);
                view.removeEventListener('viewshow', captureShow);

                if (typeof Controller === 'function') {
                    new Controller(view, routeParams || params);

                    if (beforeShowEvent) {
                        view.dispatchEvent(new CustomEvent('viewbeforeshow', { detail: beforeShowEvent.detail }));
                    }
                    if (showEvent) {
                        view.dispatchEvent(new CustomEvent('viewshow', { detail: showEvent.detail }));
                    }
                } else {
                    console.error(`[BootStrap] Loaded script did not export a constructor function: ${scriptPath}`, Controller);
                }
            }, function (reqErr) {
                console.error(`[BootStrap] RequireJS failed to load ${scriptUrl}:`, reqErr);
            });
        }

        // Try immediately during construction
        loadTargetPage(params, null, null);

        // Fallback if Emby populates `data-url` / `window.location` right before `viewbeforeshow`
        view.addEventListener('viewbeforeshow', function (ev) {
            if (!isInitialized) {
                const customEv = /** @type {CustomEvent} */ (ev);
                const eventParams = customEv.detail && customEv.detail.params ? customEv.detail.params : params;
                loadTargetPage(eventParams, customEv, null);
            }
        }, { once: true });
    }

    return BootStrapController;
});
