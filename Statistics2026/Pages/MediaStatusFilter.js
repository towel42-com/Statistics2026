define([
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_Helpers.js' }),
    'emby-radio'
], function (Helpers) {
    'use strict';

    class MediaStatusFilter {
        /**
         * @param {HTMLElement | Element} view
         * @param {string | HTMLElement | Element | null} container
         * @param {{
         *   baseId?: string,
         *   filterId?: string,
         *   mediaLabel?: string,
         *   defaultFilter?: string,
         *   isSystemDefault?: boolean,
         *   onChange?: ((value: string, flags: { showAll: boolean, showOnServer: boolean, showMissing: boolean, systemDefaultTable: boolean }) => void) | null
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
                throw new Error('MediaStatusFilter: Container element not found.');
            }

            /**
             * @type {{
             *   baseId: string,
             *   filterId: string,
             *   mediaLabel: string,
             *   defaultFilter: string,
             *   isSystemDefault: boolean,
             *   onChange: ((value: string, flags: { showAll: boolean, showOnServer: boolean, showMissing: boolean, systemDefaultTable: boolean }) => void) | null
             * }}
             */
            this.options = Object.assign({
                baseId: 'media_results',
                filterId: 'mediaDisplay',
                mediaLabel: 'Media',
                defaultFilter: 'All',
                isSystemDefault: false,
                onChange: /** @type {((value: string, flags: { showAll: boolean, showOnServer: boolean, showMissing: boolean, systemDefaultTable: boolean }) => void) | null} */ (null)
            }, options);

            /** @type {HTMLInputElement[]} */
            this.radios = [];

            this.handleRadioChange = this.handleRadioChange.bind(this);

            this.render();
            this.cacheElements();
            this.bindEvents();
        }

        render() {
            if (!this.container) {
                return;
            }

            const filterName = this.options.filterId;
            const mediaLabel = this.options.mediaLabel;

            this.container.innerHTML = `
                <div class="radioButtonsContainer" data-require="emby-radio" style="display: flex; flex-wrap: wrap; gap: 1.5em; margin-bottom: 1.5em;">
                    <label class="emby-radio-label">
                        <input is="emby-radio" type="radio" name="${filterName}" value="OnServer" />
                        <span class="radioLabel">Show ${mediaLabel} on Server?</span>
                    </label>
                    <label class="emby-radio-label">
                        <input is="emby-radio" type="radio" name="${filterName}" value="Missing" />
                        <span class="radioLabel">Show Missing ${mediaLabel}?</span>
                    </label>
                    <label class="emby-radio-label">
                        <input is="emby-radio" type="radio" name="${filterName}" value="All" />
                        <span class="radioLabel">Show All?</span>
                    </label>
                </div>
            `;
        }

        cacheElements() {
            if (!this.container) {
                this.radios = [];
                return;
            }

            this.radios = /** @type {HTMLInputElement[]} */ (
                Array.from(this.container.querySelectorAll(`input[name="${this.options.filterId}"]`))
            );
        }

        bindEvents() {
            for (let ii = 0; ii < this.radios.length; ii++) {
                const radio = this.radios[ii];
                if (radio) {
                    radio.addEventListener('change', this.handleRadioChange);
                }
            }
        }

        /**
         * @param {string} value
         * @returns {boolean}
         */
        setValue(value) {
            if (!this.container) {
                return false;
            }

            const targetRadio = /** @type {HTMLInputElement | null} */ (
                this.container.querySelector(`input[name="${this.options.filterId}"][value="${value}"]`)
            );
            if (targetRadio) {
                targetRadio.checked = true;
                return true;
            }
            return false;
        }

        /**
         * @returns {string}
         */
        getValue() {
            if (!this.container) {
                return this.options.defaultFilter;
            }

            const checkedRadio = /** @type {HTMLInputElement | null} */ (
                this.container.querySelector(`input[name="${this.options.filterId}"]:checked`)
            );
            return checkedRadio ? checkedRadio.value : this.options.defaultFilter;
        }

        /**
         * @param {Record<string, any> | null | undefined} config
         */
        applyConfig(config) {
            let found = false;
            const entries = (config && Array.isArray(config.TableInfoEntries)) ? config.TableInfoEntries : [];

            for (let ii = 0; ii < entries.length; ii++) {
                const entry = entries[ii];
                if (entry && entry.TableId == this.options.baseId) {
                    if (entry.ExtraFilter != null && entry.ExtraFilter !== '') {
                        found = this.setValue(entry.ExtraFilter);
                    }
                    break;
                }
            }

            if (!found) {
                this.setValue(this.options.defaultFilter);
            }
        }

        getFilterFlags() {
            const currentValue = this.getValue();
            const showAll = currentValue === 'All';
            const showOnServer = showAll || currentValue === 'OnServer';
            const showMissing = showAll || currentValue === 'Missing';
            const systemDefaultTable = this.options.isSystemDefault;
            return { showAll, showOnServer, showMissing, systemDefaultTable };
        }

        getExtraQueryParams() {
            const flags = this.getFilterFlags();
            /** @type {Record<string, boolean>} */
            const queryParams = {};
            if (flags.showOnServer) {
                queryParams.ShowOnServer = true;
            }
            if (flags.showMissing) {
                queryParams.ShowMissing = true;
            }
            queryParams.SystemDefaultTable = !!flags.systemDefaultTable;
            return queryParams;
        }

        /**
         * @param {Event} e
         */
        handleRadioChange(e) {
            const inputEl = /** @type {HTMLInputElement | null} */ (e.target);
            const selectedValue = inputEl ? inputEl.value : this.getValue();

            Helpers.getUserPluginConfig().then((config) => {
                if (!Array.isArray(config.TableInfoEntries)) {
                    config.TableInfoEntries = [];
                }
                let found = false;

                for (let ii = 0; ii < config.TableInfoEntries.length; ii++) {
                    const entry = config.TableInfoEntries[ii];
                    if (entry && entry.TableId == this.options.baseId) {
                        entry.ExtraFilter = selectedValue;
                        found = true;
                        break;
                    }
                }

                if (!found) {
                    config.TableInfoEntries.push({
                        TableId: this.options.baseId,
                        ExtraFilter: selectedValue
                    });
                }

                Helpers.updateUserPluginConfiguration(config);
            });

            const onChange = this.options.onChange;
            if (typeof onChange === 'function') {
                onChange(selectedValue, this.getFilterFlags());
            }
        }

        destroy() {
            for (let ii = 0; ii < this.radios.length; ii++) {
                const radio = this.radios[ii];
                if (radio) {
                    radio.removeEventListener('change', this.handleRadioChange);
                }
            }
            this.radios = [];
            if (this.container) {
                this.container.innerHTML = '';
            }
        }
    }

    return MediaStatusFilter;
});
