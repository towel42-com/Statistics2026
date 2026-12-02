define([
    ApiClient.getUrl('web/configurationpage?name=Statistics2026_Pages_Helpers.js'),
    'emby-textarea'
], function (Helpers) {
    'use strict';

    class SearchLocations {
        constructor(view, container, options = {}) {
            this.view = view;
            this.container = typeof container === 'string'
                ? this.view.querySelector(container)
                : container;

            if (!this.container) {
                throw new Error('SearchLocations: Container element not found.');
            }

            this.options = Object.assign({
                settingsKey: 'movieSettings',
                isUserConfig: false,
                label: 'URLS to search for missing Media (One per line):',
                description: 'Enter each url on a line, end with an = as the search key will be added.',
                helpTitle: 'Search Locations for Missing Videos',
                helpText: 'URLs to the search location for missing videos ie "https://www.google.com/search?q="',
                rows: 6,
                debounceDelay: 1000,
                onLoad: null,
                onSave: null
            }, options);

            this.saveTimeout = null;
            this.fadeTimeout = null;

            this.handleInput = this.handleInput.bind(this);
            this.handleBlur = this.handleBlur.bind(this);
            this.handleHelpClick = this.handleHelpClick.bind(this);

            this.render();
            this.cacheElements();
            this.bindEvents();
        }

        render() {
            this.container.innerHTML = `
                <div class="textareaContainer filterContainer" style="margin-top: 2em; display: inline-flex; flex-direction: column; align-items: center;">
                    <label for="searchLocations" style="margin-bottom: 8px; text-align: center; width: 100%;">
                        ${this.options.label}
                        <i class="md-icon" id="searchLocationsHelp" style="vertical-align: middle; cursor: pointer;">info</i>
                    </label>

                    <textarea is="emby-textarea" id="searchLocations" rows="${this.options.rows}" style="width: 100%; min-width: 380px; box-sizing: border-box;"></textarea>

                    <div class="fieldDescription" style="display: flex; justify-content: center; gap: 15px; margin-top: 5px; width: 100%; text-align: center;">
                        <span>${this.options.description}</span>
                        <span id="searchLocationsAutosaveStatus" style="font-weight: bold; color: #52b788; opacity: 0; transition: opacity 0.3s;">Saved</span>
                    </div>
                </div>
            `;
        }

        cacheElements() {
            this.textareaEl = this.container.querySelector('#searchLocations');
            this.helpIconEl = this.container.querySelector('#searchLocationsHelp');
            this.statusEl = this.container.querySelector('#searchLocationsAutosaveStatus');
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
            Helpers.showInfo(this.options.helpTitle, this.options.helpText);
        }

        handleInput() {
            if (this.statusEl) {
                this.statusEl.textContent = 'Unsaved Changes...';
                this.statusEl.style.color = '#e63946';
                this.statusEl.style.opacity = '1';
            }

            clearTimeout(this.saveTimeout);
            this.saveTimeout = setTimeout(() => {
                this.save();
            }, this.options.debounceDelay);
        }

        handleBlur() {
            clearTimeout(this.saveTimeout);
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

        setValues(values) {
            if (this.textareaEl) {
                this.textareaEl.value = Array.isArray(values) ? values.join('\n') : '';
            }
        }

        loadPage(view, params) {
            const targetView = view || this.view;
            const settingsKey = this.options.settingsKey;

            if (typeof this.options.onLoad === 'function') {
                return Promise.resolve(this.options.onLoad(targetView, params)).then((values) => {
                    if (Array.isArray(values)) {
                        this.setValues(values);
                    }
                });
            }

            if (this.options.isUserConfig) {
                return Helpers.getUserPluginConfig().then((config) => {
                    const searchLocations = (config && config[settingsKey] && config[settingsKey].searchLocations) || [];
                    const inputEl = targetView.querySelector('#searchLocations');
                    if (inputEl) {
                        inputEl.value = searchLocations.join('\n');
                    }
                });
            }

            return Helpers.getUserPluginConfig().then((config) => {
                const searchLocations = (config && config[settingsKey] && config[settingsKey].searchLocations) || [];
                const inputEl = targetView.querySelector('#searchLocations');
                if (inputEl) {
                    inputEl.value = searchLocations.join('\n');
                }
            });
        }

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

                    clearTimeout(this.fadeTimeout);
                    this.fadeTimeout = setTimeout(() => {
                        if (this.statusEl) {
                            this.statusEl.style.opacity = '0';
                        }
                    }, 2000);
                }
            };

            if (typeof this.options.onSave === 'function') {
                return Promise.resolve(this.options.onSave(searchUrls)).then(onSaveComplete);
            }

            if (this.options.isUserConfig) {
                return Helpers.getUserPluginConfig().then((config) => {
                    config[settingsKey] = config[settingsKey] || {};
                    config[settingsKey].searchLocations = searchUrls;
                    return Helpers.saveUserPluginConfig(config);
                }).then(onSaveComplete);
            }

            return Helpers.getUserPluginConfig().then((config) => {
                config[settingsKey] = config[settingsKey] || {};
                config[settingsKey].searchLocations = searchUrls;
                return Helpers.updateUserPluginConfiguration(config);
            }).then((result) => {
                onSaveComplete();
                if (typeof Dashboard !== 'undefined' && Dashboard.processPluginConfigurationUpdateResult) {
                    Dashboard.processPluginConfigurationUpdateResult(result);
                }
            });
        }

        destroy() {
            clearTimeout(this.saveTimeout);
            clearTimeout(this.fadeTimeout);

            if (this.textareaEl) {
                this.textareaEl.removeEventListener('input', this.handleInput);
                this.textareaEl.removeEventListener('blur', this.handleBlur);
            }
            if (this.helpIconEl) {
                this.helpIconEl.removeEventListener('click', this.handleHelpClick);
            }

            this.container.innerHTML = '';
        }
    }

    return SearchLocations;
});
