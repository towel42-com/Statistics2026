define([
    ApiClient.getUrl('web/configurationpage?name=Statistics2026_Pages_Helpers.js'),
    'emby-radio'
], function (Helpers) {
    'use strict';

    class MediaStatusFilter {
        constructor(view, container, options = {}) {
            this.view = view;
            this.container = typeof container === 'string'
                ? this.view.querySelector(container)
                : container;

            if (!this.container) {
                throw new Error('MediaStatusFilter: Container element not found.');
            }

            this.options = Object.assign({
                baseId: 'media_results',
                filterId: 'mediaDisplay',
                mediaLabel: 'Media',
                defaultFilter: 'All',
                isSystemDefault: false,
                onChange: null
            }, options);

            this.handleRadioChange = this.handleRadioChange.bind(this);

            this.render();
            this.cacheElements();
            this.bindEvents();
        }

        render() {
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
            this.radios = Array.from(this.container.querySelectorAll(`input[name="${this.options.filterId}"]`));
        }

        bindEvents() {
            for (let ii = 0; ii < this.radios.length; ii++) {
                this.radios[ii].addEventListener('change', this.handleRadioChange);
            }
        }

        setValue(value) {
            const targetRadio = this.container.querySelector(`input[name="${this.options.filterId}"][value="${value}"]`);
            if (targetRadio) {
                targetRadio.checked = true;
                return true;
            }
            return false;
        }

        getValue() {
            const checkedRadio = this.container.querySelector(`input[name="${this.options.filterId}"]:checked`);
            return checkedRadio ? checkedRadio.value : this.options.defaultFilter;
        }

        applyConfig(config) {
            let found = false;
            const entries = (config && config.TableSortEntries) || [];

            for (let ii = 0; ii < entries.length; ii++) {
                const entry = entries[ii];
                if (entry.TableId == this.options.baseId) {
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

        handleRadioChange(e) {
            const selectedValue = e.target.value;

            Helpers.getUserPluginConfig().then((config) => {
                config.TableSortEntries = config.TableSortEntries || [];
                let found = false;

                for (let ii = 0; ii < config.TableSortEntries.length; ii++) {
                    const entry = config.TableSortEntries[ii];
                    if (entry.TableId == this.options.baseId) {
                        entry.ExtraFilter = selectedValue;
                        found = true;
                        break;
                    }
                }

                if (!found) {
                    config.TableSortEntries.push({
                        TableId: this.options.baseId,
                        ExtraFilter: selectedValue
                    });
                }

                Helpers.updateUserPluginConfiguration(config);
            });

            if (typeof this.options.onChange === 'function') {
                this.options.onChange(selectedValue, this.getFilterFlags());
            }
        }

        destroy() {
            for (let ii = 0; ii < this.radios.length; ii++) {
                this.radios[ii].removeEventListener('change', this.handleRadioChange);
            }
            this.radios = [];
            this.container.innerHTML = '';
        }
    }

    return MediaStatusFilter;
});
