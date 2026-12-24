define([
    'baseView',
    'loading',
    'toast',
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_Helpers.js' }),
    'emby-button'
],
    function (BaseView, loading, toast, Helpers) {
        'use strict';

        /**
         * @typedef {{ snapshot: string }} PageState
         */

        /** @type {ReadonlyArray<{ prop: string, selector: string }>} */
        var SETTINGS_FIELDS = [
            { prop: 'trackUserWatchData', selector: '#trackUserWatchData' },
            { prop: 'trackActors', selector: '#trackActors' },
            { prop: 'trackMissingEpisodes', selector: '#trackMissingEpisodes' },
            { prop: 'trackCollections', selector: '#trackCollections' },
            { prop: 'trackMissingMovies', selector: '#trackMissingMovies' },
            { prop: 'provideStreamingInfo', selector: '#provideStreamingInfo' }
        ];

        /**
         * @this {{ st?: PageState, load?: () => void }}
         * @param {HTMLElement} view
         * @param {*} params
         */
        function View(view, params) {
            BaseView.apply(this, arguments);
            var self = this;

            var $ = function (sel) {
                return view.querySelector(sel);
            };

            /** @type {PageState} */
            var st = {
                snapshot: ''
            };
            self.st = st;

            /**
             * Finds an input element within the view and casts it to HTMLInputElement.
             * @param {string} selector - The CSS selector for the element.
             * @returns {HTMLInputElement} The typed input element.
             */
            function getCheckbox(selector) {
                var element = /** @type {HTMLInputElement | null} */ (view.querySelector(selector));
                if (!element) {
                    throw new Error('Element not found: ' + selector);
                }
                return element;
            }

            /**
             * Reads the current effective settings state from the form.
             * @returns {Record<string, boolean>}
             */
            function readFormSettings() {
                /** @type {Record<string, boolean>} */
                var out = {};
                var collectionsEnabled = getCheckbox('#trackCollections').checked;

                SETTINGS_FIELDS.forEach(function (field) {
                    var checked = getCheckbox(field.selector).checked;
                    if (field.prop === 'trackMissingMovies' && !collectionsEnabled) {
                        checked = false;
                    }
                    out[field.prop] = checked;
                });

                return out;
            }

            function formState() {
                return JSON.stringify(readFormSettings());
            }

            function markDirty() {
                var dirty = /** @type {HTMLElement | null} */ ($('.statsDirty'));
                if (dirty) {
                    dirty.hidden = formState() === st.snapshot;
                }
            }

            function updateTrackMissingMovies() {
                var trackCollections = getCheckbox('#trackCollections');
                var trackMissingMovies = getCheckbox('#trackMissingMovies');
                var enabled = trackCollections.checked;
                var line = $('.missingMoviesLine');

                if (line) {
                    line.classList.toggle('statsDim', !enabled);
                }
                trackMissingMovies.disabled = !enabled;
                if (!enabled) {
                    trackMissingMovies.checked = false;
                }
            }

            var form = /** @type {HTMLFormElement} */ (view.querySelector('form'));
            form.addEventListener('input', markDirty);
            form.addEventListener('change', markDirty);
            getCheckbox('#trackCollections').addEventListener('change', function () {
                updateTrackMissingMovies();
                markDirty();
            });

            form.addEventListener('submit',
                function (e) {
                    e.preventDefault();
                    loading.show();
                    ApiClient.getPluginConfiguration(Helpers.pluginId).then(
                        function (config) {
                            config = config || {};
                            config.configSettings = config.configSettings || {};

                            var values = readFormSettings();
                            SETTINGS_FIELDS.forEach(function (field) {
                                config.configSettings[field.prop] = values[field.prop];
                            });
                            config.configSettings.beenConfigured = true;
                            return ApiClient.updatePluginConfiguration(Helpers.pluginId, config);
                        }
                    ).then(
                        function (result) {
                            st.snapshot = formState();
                            markDirty();
                            loading.hide();
                            Dashboard.processPluginConfigurationUpdateResult(result);
                        },
                        function () {
                            loading.hide();
                            toast('Saving failed.');
                        }
                    );
                    return false;
                }
            );

            self.load = function () {
                loading.show();
                ApiClient.getPluginConfiguration(Helpers.pluginId).then(
                    /**
                     * Populates UI checkboxes from the retrieved configuration object.
                     * @param {any} config - The plugin configuration object.
                     * @returns {void}
                     */
                    function (config) {
                        var settings = (config && config.configSettings) ? config.configSettings : {};

                        SETTINGS_FIELDS.forEach(function (field) {
                            var value = settings[field.prop];
                            getCheckbox(field.selector).checked = Boolean(value === undefined || value);
                        });

                        updateTrackMissingMovies();
                        st.snapshot = formState();
                        markDirty();
                        loading.hide();
                    },
                    /**
                     * Handles errors when loading plugin configuration fails.
                     * @param {any} error - The error object returned by ApiClient.
                     * @returns {void}
                     */
                    function (error) {
                        loading.hide();
                        toast('Could not load the settings. ' + error);
                    }
                );
            };
        }

        Object.assign(View.prototype, BaseView.prototype);

        View.prototype.onResume = function (options) {
            BaseView.prototype.onResume.apply(this, arguments);
            this.load();
        };

        return View;
    });
