define([
    ApiClient.getUrl('web/configurationpage?name=Statistics2026_Pages_Helpers.js'),
    'toast',
    'emby-textarea',
    'emby-checkbox'
], function (Helpers, toast) {
    'use strict';

    class CollectionFilter {
        constructor(view, container, options = {}) {
            this.view = view;
            this.container = typeof container === 'string'
                ? this.view.querySelector(container)
                : container;

            if (!this.container) {
                throw new Error('CollectionFilter: Container element not found.');
            }

            this.options = Object.assign({
                isGlobalFilter: true,
                systemDefaultsLabel: 'Use system defaults',
                useSystemDefaults: false,
                onSystemDefaultsChanged: null,
                label: 'Missing Movies and Collection Filter (Regular Expressions, one per line):',
                description: 'Enter each regex on a new line.',
                helpTitle: 'Collection Filter',
                helpText: 'Regular expressions or strings, that when matched remove the matches from the missing report.',
                rows: 6,
                debounceDelay: 1000
            }, options);

            this.useSystemDefaults = !!this.options.useSystemDefaults;
            this.saveTimeout = null;
            this.fadeTimeout = null;

            this.handleInput = this.handleInput.bind(this);
            this.handleBlur = this.handleBlur.bind(this);
            this.handleHelpClick = this.handleHelpClick.bind(this);
            this.handleSystemDefaultsChange = this.handleSystemDefaultsChange.bind(this);

            this.render();
            this.cacheElements();
            this.bindEvents();
            this.updateDisabledState();
        }

        render() {
            const systemDefaultsHtml = this.options.isGlobalFilter ? ''
                : `
                    <div class="checkboxContainer checkboxContainer-withDescription" style="margin-top: 1.5em; margin-bottom: 0.5em;">
                        <label class="emby-checkbox-label">
                            <input is="emby-checkbox" type="checkbox" class="collectionfilter-systemdefaults" ${this.useSystemDefaults ? 'checked' : ''} />
                            <span>${this.options.systemDefaultsLabel}</span>
                        </label>
                    </div>
                `;

            this.container.innerHTML = `
                ${systemDefaultsHtml}
                <div class="textareaContainer filterContainer collectionfilter-body" style="margin-top: ${this.options.isGlobalFilter ? '2em' : '0.5em'}; display: inline-flex; flex-direction: column; align-items: center;">
                    <label for="collectionFilterList" style="margin-bottom: 8px; text-align: center; width: 100%;">
                        ${this.options.label}
                        <i class="md-icon" id="collectionFilterHelp" style="vertical-align: middle; cursor: pointer;">info</i>
                    </label>

                    <textarea is="emby-textarea" id="collectionFilterList" rows="${this.options.rows}" style="width: 100%; min-width: 380px; box-sizing: border-box;"></textarea>

                    <div class="fieldDescription" style="display: flex; justify-content: center; gap: 15px; margin-top: 5px; width: 100%; text-align: center;">
                        <span>${this.options.description}</span>
                        <span id="collectionAutosaveStatus" style="font-weight: bold; color: #52b788; opacity: 0; transition: opacity 0.3s;">Saved</span>
                    </div>
                </div>
            `;
        }

        cacheElements() {
            this.systemDefaultsCheckbox = this.container.querySelector('.collectionfilter-systemdefaults');
            this.bodyEl = this.container.querySelector('.collectionfilter-body');
            this.textareaEl = this.container.querySelector('#collectionFilterList');
            this.helpIconEl = this.container.querySelector('#collectionFilterHelp');
            this.statusEl = this.container.querySelector('#collectionAutosaveStatus');
        }

        bindEvents() {
            if (this.systemDefaultsCheckbox) {
                this.systemDefaultsCheckbox.addEventListener('change', this.handleSystemDefaultsChange);
            }
            if (this.textareaEl) {
                this.textareaEl.addEventListener('input', this.handleInput);
                this.textareaEl.addEventListener('blur', this.handleBlur);
            }
            if (this.helpIconEl) {
                this.helpIconEl.addEventListener('click', this.handleHelpClick);
            }
        }

        setUseSystemDefaults(value) {
            this.useSystemDefaults = !!value;
            if (this.systemDefaultsCheckbox) {
                this.systemDefaultsCheckbox.checked = this.useSystemDefaults;
            }
            this.updateDisabledState();
        }

        updateDisabledState() {
            const isDisabled = !this.options.isGlobalFilter && this.useSystemDefaults;

            if (this.textareaEl) {
                this.textareaEl.disabled = isDisabled;
            }
            if (this.bodyEl) {
                this.bodyEl.style.opacity = isDisabled ? '0.5' : '1';
                this.bodyEl.style.pointerEvents = isDisabled ? 'none' : '';
            }
        }

        handleSystemDefaultsChange() {
            const checked = !!(this.systemDefaultsCheckbox && this.systemDefaultsCheckbox.checked);
            this.setUseSystemDefaults(checked);

            if (typeof this.options.onSystemDefaultsChanged === 'function') {
                this.options.onSystemDefaultsChanged(this.useSystemDefaults);
            }

            clearTimeout(this.saveTimeout);
            this.save();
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

        loadPage(view) {
            const targetView = view || this.view;

            return Helpers.getUserPluginConfig().then((config) => {
                const movieSettings = (config && config.movieSettings) || {};
                const userReportSettings = (config && config.userReportSettings) || {};
                const collectionFilters = movieSettings.CollectionFiltersForMissingMovies || [];

                const inputEl = targetView.querySelector('#collectionFilterList');
                if (inputEl) {
                    inputEl.value = collectionFilters.join('\n');
                }

                if (!this.options.isGlobalFilter) {
                    this.setUseSystemDefaults(!!userReportSettings.useServerCollectionFilterDefaults);
                }
            });
        }

        load() {
            return this.loadPage(this.view);
        }

        save() {
            const missingMovieFilters = this.getValues();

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
                toast('Settings saved');
            };

            let configPromise = this.options.isGlobalFilter ? ApiClient.getPluginConfiguration(Helpers.pluginId) : Helpers.getUserPluginConfig();

            return configPromise.then((config) => {
                config.movieSettings = config.movieSettings || {};
                config.movieSettings.CollectionFiltersForMissingMovies = missingMovieFilters;

                if (!this.options.isGlobalFilter) {
                    config.userReportSettings = config.userReportSettings || {};
                    config.userReportSettings.useServerCollectionFilterDefaults = this.useSystemDefaults;
                }

                return this.options.isGlobalFilter ? ApiClient.updatePluginConfiguration(Helpers.pluginId, config) : Helpers.updateUserPluginConfiguration(config);
            })
                .then(onSaveComplete)
                .catch((err) => {
                    if (this.statusEl) {
                        this.statusEl.textContent = 'Error saving';
                        this.statusEl.style.color = '#e63946';
                    }
                    toast('Error saving settings');
                    console.error(err);
                });
        }

        destroy() {
            clearTimeout(this.saveTimeout);
            clearTimeout(this.fadeTimeout);

            if (this.systemDefaultsCheckbox) {
                this.systemDefaultsCheckbox.removeEventListener('change', this.handleSystemDefaultsChange);
            }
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

    return CollectionFilter;
});
