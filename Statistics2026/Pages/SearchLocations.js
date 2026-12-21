define([
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_Helpers.js' }),
    'emby-textarea'
], function (Helpers) {
    'use strict';

    class SearchLocations {
        /**
         * @param {HTMLElement | Element} view
         * @param {string | HTMLElement | Element | null} container
         * @param {{
         *   settingsKey?: string,
         *   label?: string,
         *   description?: string,
         *   helpTitle?: string,
         *   helpText?: string,
         *   helpTextHtml?: string,
         *   rows?: number,
         *   debounceDelay?: number,
         *   onLoad?: ((view: HTMLElement | Element, params: any) => any) | null,
         *   onSave?: ((searchUrls: string[]) => any) | null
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
                throw new Error('SearchLocations: Container element not found.');
            }

            /**
             * @type {{
             *   settingsKey: string,
             *   label: string,
             *   description: string,
             *   helpTitle: string,
             *   helpText: string,
             *   helpTextHtml: string,
             *   rows: number,
             *   debounceDelay: number,
             *   onLoad: ((view: HTMLElement | Element, params: any) => any) | null,
             *   onSave: ((searchUrls: string[]) => any) | null
             * }}
             */
            this.options = Object.assign({
                settingsKey: 'mediaSettings',
                label: 'URLS to search for missing Media (One per line):',
                description: 'Use the format Descriptive Name \<URL\>\nEnter each entry on a line, see help for detailed description.',
                helpTitle: 'Search Locations for Missing Videos',
                helpTextHtml:
                    `<span style="text-align: center; display: inline-block; white-space: pre-line;">
                    URLs to the search location for missing videos.
                    When generating the URL
                    <span style="text-align: left !important; display: inline-block; white-space: normal !important;">
                        <ul>
                            <li>{key} is replaced with the search key</li>
                            <ul>
                                <li>For movies, {key} replaced with the movie name and year</li>
                                <li>For TV Episodes, {key} replaced with the series name followed by the season, episode and year</li>
                            </ul>
                            <li>{name} is replaced with the name of the series or movie</li>
                            <li>{season} is replaced with SXX for the season</li>
                            <li>{episode} is replaced with EXX for the episode</li>
                            <li>{year} is replaced with the 4 digit year</li>
                        </ul>
                    </span>
                    ie 'Google &lt;https://www.google.com/search?q={key}&gt;'.`,
                helpText: '',
                rows: 6,
                debounceDelay: 1000,
                onLoad: /** @type {((view: HTMLElement | Element, params: any) => any) | null} */ (null),
                onSave: /** @type {((searchUrls: string[]) => any) | null} */ (null)
            }, options);

            /** @type {ReturnType<typeof setTimeout> | undefined} */
            this.saveTimeout = undefined;
            /** @type {ReturnType<typeof setTimeout> | undefined} */
            this.fadeTimeout = undefined;

            /** @type {HTMLTextAreaElement | null} */
            this.textareaEl = null;
            /** @type {HTMLElement | null} */
            this.helpIconEl = null;
            /** @type {HTMLElement | null} */
            this.statusEl = null;

            this.handleInput = this.handleInput.bind(this);
            this.handleBlur = this.handleBlur.bind(this);
            this.handleHelpClick = this.handleHelpClick.bind(this);

            this.render();
            this.cacheElements();
            this.bindEvents();
        }

        render() {
            if (!this.container) {
                return;
            }

            const descText = encodeURIComponent(this.options.description);
            this.container.innerHTML = `
                <div class="textareaContainer filterContainer" style="margin-top: 2em; margin-bottom: 2em; display: inline-flex; flex-direction: column; align-items: center;">
                    <label for="searchLocations" style="margin-bottom: 8px; text-align: center; width: 100%;">
                        ${this.options.label}
                        <i class="md-icon" id="searchLocationsHelp" style="vertical-align: middle; cursor: pointer;">info</i>
                    </label>

                    <textarea is="emby-textarea" id="searchLocations" rows="${this.options.rows}" style="width: 100%; min-width: 380px; box-sizing: border-box;"></textarea>

                    <div class="fieldDescription" style="display: flex; justify-content: center; gap: 15px; margin-top: 5px; width: 100%; text-align: center;">
                        <span style="text-align: center; display: inline-block; white-space:pre-line;">${this.options.description}</span>
                        <span id="searchLocationsAutosaveStatus" style="font-weight: bold; color: #52b788; opacity: 0; transition: opacity 0.3s;">Saved</span>
                    </div>
                </div>
            `;
        }

        cacheElements() {
            if (!this.container) {
                return;
            }

            this.textareaEl = /** @type {HTMLTextAreaElement | null} */ (
                this.container.querySelector('#searchLocations')
            );
            this.helpIconEl = /** @type {HTMLElement | null} */ (
                this.container.querySelector('#searchLocationsHelp')
            );
            this.statusEl = /** @type {HTMLElement | null} */ (
                this.container.querySelector('#searchLocationsAutosaveStatus')
            );
        }

        bindEvents() {
            if (this.textareaEl) {
                this.textareaEl.addEventListener('input', this.handleInput);
                this.textareaEl.addEventListener('blur', this.handleBlur);
            }
            if (this.helpIconEl) {
                this.helpIconEl.addEventListener('click', this.handleHelpClick);
            }
        }

        handleHelpClick() {
            if (this.options.helpTextHtml !== undefined) {
                Helpers.showInfo(this.options.helpTitle, this.options.helpTextHtml, true);
            }
            else {
                Helpers.showInfo(this.options.helpTitle, this.options.helpText, false);
            }
        }

        handleInput() {
            if (this.statusEl) {
                this.statusEl.textContent = 'Unsaved Changes...';
                this.statusEl.style.color = '#e63946';
                this.statusEl.style.opacity = '1';
            }

            if (this.saveTimeout !== undefined) {
                clearTimeout(this.saveTimeout);
            }
            this.saveTimeout = setTimeout(() => {
                this.save();
            }, this.options.debounceDelay);
        }

        handleBlur() {
            if (this.saveTimeout !== undefined) {
                clearTimeout(this.saveTimeout);
            }
            this.save();
        }

        getValues() {
            if (!this.textareaEl) {
                return [];
            }

            return this.textareaEl.value
                .split('\n')
                .map(line => line.trim())
                .filter(line => line.length > 0);
        }

        /**
         * @param {string[]} values
         */
        setValues(values) {
            if (this.textareaEl) {
                this.textareaEl.value = Array.isArray(values) ? values.join('\n') : String(values ?? '');
            }
        }

        /**
         * @param {HTMLElement | Element} [view]
         * @param {any} [params]
         */
        loadPage(view, params) {
            const targetView = view || this.view;
            const settingsKey = this.options.settingsKey;
            const onLoad = this.options.onLoad;

            if (typeof onLoad === 'function') {
                return Promise.resolve(onLoad(targetView, params)).then((values) => {
                    if (Array.isArray(values)) {
                        this.setValues(values);
                    }
                });
            }

            // its always based on the current user, but only for admins
            return Helpers.getUserPluginConfig().then((config) => {
                const searchLocations = (config && config[settingsKey] && config[settingsKey].searchLocations) || [];
                this.setValues(searchLocations)
            });
        }

        /**
         * @param {any} [params]
         */
        load(params) {
            return this.loadPage(this.view, params);
        }

        save() {
            const searchUrls = this.getValues();
            const settingsKey = this.options.settingsKey;

            if (this.statusEl) {
                this.statusEl.textContent = 'Saving...';
                this.statusEl.style.color = '#ffb703';
                this.statusEl.style.opacity = '1';
            }

            const onSaveComplete = () => {
                if (this.statusEl) {
                    this.statusEl.textContent = 'Saved';
                    this.statusEl.style.color = '#52b788';

                    if (this.fadeTimeout !== undefined) {
                        clearTimeout(this.fadeTimeout);
                    }
                    this.fadeTimeout = setTimeout(() => {
                        if (this.statusEl) {
                            this.statusEl.style.opacity = '0';
                        }
                    }, 2000);
                }
            };

            const onSave = this.options.onSave;
            if (typeof onSave === 'function') {
                return Promise.resolve(onSave(searchUrls)).then(onSaveComplete);
            }

            return Helpers.getUserPluginConfig().then((config) => {
                config[settingsKey] = config[settingsKey] || {};
                config[settingsKey].searchLocations = searchUrls;
                return Helpers.updateUserPluginConfiguration(config);
            }).then((result) => {
                onSaveComplete();
                if (typeof Dashboard !== 'undefined' && /** @type {any} */ (Dashboard).processPluginConfigurationUpdateResult) {
                    /** @type {any} */ (Dashboard).processPluginConfigurationUpdateResult(result);
                }
            });
        }

        destroy() {
            if (this.saveTimeout !== undefined) {
                clearTimeout(this.saveTimeout);
            }
            if (this.fadeTimeout !== undefined) {
                clearTimeout(this.fadeTimeout);
            }

            if (this.textareaEl) {
                this.textareaEl.removeEventListener('input', this.handleInput);
                this.textareaEl.removeEventListener('blur', this.handleBlur);
            }
            if (this.helpIconEl) {
                this.helpIconEl.removeEventListener('click', this.handleHelpClick);
            }

            if (this.container) {
                this.container.innerHTML = '';
            }
        }
    }

    return SearchLocations;
});
