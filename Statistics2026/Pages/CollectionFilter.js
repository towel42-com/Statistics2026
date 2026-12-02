define([
    ApiClient.getUrl('web/configurationpage?name=Statistics2026_Pages_Helpers.js'),
    'emby-textarea'
], function (Helpers) {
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
                label: 'Missing Movies and Collection Filter (Regular Expressions, one per line):',
                description: 'Enter each regex on a new line.',
                helpTitle: 'Collection Filter',
                helpText: 'Regular expressions or strings, that when matched remove the matches from the missing report.',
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
            this.textareaEl = this.container.querySelector('#collectionFilterList');
            this.helpIconEl = this.container.querySelector('#collectionFilterHelp');
            this.statusEl = this.container.querySelector('#collectionAutosaveStatus');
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

        loadPage(view) {
            const targetView = view || this.view;

            return Helpers.getUserPluginConfig().then((config) => {
                const collectionFilters = (config && config.movieSettings && config.movieSettings.CollectionFiltersForMissingMovies) || [];
                const inputEl = targetView.querySelector('#collectionFilterList');
                if (inputEl) {
                    inputEl.value = collectionFilters.join('\n');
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

            return Helpers.getUserPluginConfig().then((config) => {
                config.movieSettings = config.movieSettings || {};
                config.movieSettings.CollectionFiltersForMissingMovies = missingMovieFilters;
                return Helpers.updateUserPluginConfiguration(config);
            })
                .then(onSaveComplete)
                .catch(function (err) {
                    toast('Error saving settings');
                    console.error(err);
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

    return CollectionFilter;
});
