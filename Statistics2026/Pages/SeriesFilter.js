define([
    ApiClient.getUrl('web/configurationpage?name=Statistics2026_Pages_Helpers.js'),
    'toast',
    'emby-checkbox',
    'emby-input'
], function (Helpers, toast) {
    'use strict';

    class SeriesFilter {
        constructor(view, container, options = {}) {
            this.view = view;
            this.container = typeof container === 'string'
                ? this.view.querySelector(container)
                : container;

            if (!this.container) {
                throw new Error('SeriesFilter: Container element not found.');
            }

            this.options = Object.assign({
                baseId: 'seriesFilter',
                baseUrl: 'Statistics2026/series_filters',
                saveUrl: 'Statistics2026/set_series_filter',
                title: 'Missing Series Filter',
                description: 'Set the seasons to track missing episodes.  Uncheck to no longer track.  Set the minimum and/or maximum season to track.',
                tableOptions: {
                    paginationSize: 25,
                    paginationSizeSelector: [5, 10, 25, 50, 100, 250],
                    maxHeight: '380px'
                }
            }, options);

            this.table = null;
            this.onItemChanged = this.onItemChanged.bind(this);

            this.render();
        }

        render() {
            this.container.innerHTML = `
                <div class="inputContainer">
                    <div class="sectionTitle" style="margin-top: 2em; margin-bottom: 0.5em;">${this.options.title}</div>
                    <p class="fieldDescription" style="margin-top: 0; margin-bottom: 1.5em;">
                        ${this.options.description}
                    </p>

                    <div id="${this.options.baseId}_table" style="width:95%; margin-bottom: 100px;"></div>
                </div>
            `;
        }

        saveSeriesFilterItem(filterItem) {
            const baseUrl = ApiClient.getUrl(this.options.saveUrl);

            const params = {
                series_id: filterItem.SeriesId || '',
                track_series: !!filterItem.TrackSeries,
                track_specials: !!filterItem.TrackSpecials,
                min_season: filterItem.MinSeason !== null && filterItem.MinSeason !== undefined ? filterItem.MinSeason : -1,
                max_season: filterItem.MaxSeason !== null && filterItem.MaxSeason !== undefined ? filterItem.MaxSeason : -1,
            };

            const queryString = new URLSearchParams(params).toString();
            const finalUrl = `${baseUrl}?${queryString}`;

            ApiClient.ajax({
                type: 'POST',
                url: finalUrl,
                dataType: 'text'
            }).then(function () {
                console.log(`Successfully updated configuration for Series ID: ${filterItem.SeriesId}`);
                toast('Settings saved');
            }).catch(function (error) {
                console.error('Plugin endpoint failed:', error);
                toast('Failed to save settings');
            });
        }

        getSeriesFilterTabulatorColumns() {
            const onItemChanged = this.onItemChanged;

            return [
                {
                    title: 'Series Name (Year)',
                    field: 'SeriesName',
                    sorter: 'string',
                    hozAlign: 'left',
                    vertAlign: 'middle',
                    headerFilter: 'input',
                    headerFilterPlaceholder: 'Filter Series...',
                    tooltip: function (e, cell) {
                        const item = cell.getRow().getData();
                        return item.PremiereYear && item.PremiereYear > 0
                            ? `${item.Name} (${item.PremiereYear})`
                            : item.Name;
                    },
                    formatter: function (cell) {
                        const item = cell.getRow().getData();
                        const yearString = (item.PremiereYear && item.PremiereYear > 0)
                            ? `(${item.PremiereYear})`
                            : '';

                        const wrapper = document.createElement('span');
                        wrapper.style.fontWeight = '500';
                        wrapper.innerHTML = `${item.Name} <span style="opacity: 0.6; font-size: 0.9em; margin-left: 4px;">${yearString}</span>`;
                        return wrapper;
                    }
                },
                {
                    title: 'Track Series?',
                    field: 'TrackSeries',
                    sorter: 'boolean',
                    hozAlign: 'left',
                    vertAlign: 'middle',
                    headerFilter: 'list',
                    headerFilterParams: { values: { '': 'All', '1': 'Yes', '0': 'No' } },
                    formatter: function (cell) {
                        const item = cell.getRow().getData();
                        const label = document.createElement('label');
                        label.className = 'emby-checkbox-label';
                        label.innerHTML = `
                            <input is="emby-checkbox" type="checkbox" class="seriesfilter-trackseries" ${item.TrackSeries ? 'checked' : ''} />
                            <span class="checkboxLabel">${item.TrackSeries ? 'Yes' : 'No'}</span>
                        `;

                        const checkbox = label.querySelector('input');
                        const textSpan = label.querySelector('.checkboxLabel');

                        checkbox.addEventListener('change', function () {
                            item.TrackSeries = checkbox.checked;
                            textSpan.textContent = item.TrackSeries ? 'Yes' : 'No';
                            onItemChanged(item, 'TrackSeries');
                        });

                        return label;
                    }
                },
                {
                    title: 'Track Specials?',
                    field: 'TrackSpecials',
                    sorter: 'boolean',
                    hozAlign: 'left',
                    vertAlign: 'middle',
                    headerFilter: 'list',
                    headerFilterParams: { values: { '': 'All', '1': 'Yes', '0': 'No' } },
                    formatter: function (cell) {
                        const item = cell.getRow().getData();
                        const label = document.createElement('label');
                        label.className = 'emby-checkbox-label';
                        label.innerHTML = `
                            <input is="emby-checkbox" type="checkbox" class="seriesfilter-trackspecials" ${item.TrackSpecials ? 'checked' : ''} />
                            <span class="checkboxLabel">${item.TrackSpecials ? 'Yes' : 'No'}</span>
                        `;

                        const checkbox = label.querySelector('input');
                        const textSpan = label.querySelector('.checkboxLabel');

                        checkbox.addEventListener('change', function () {
                            item.TrackSpecials = checkbox.checked;
                            textSpan.textContent = item.TrackSpecials ? 'Yes' : 'No';
                            onItemChanged(item, 'TrackSpecials');
                        });

                        return label;
                    }
                },
                {
                    title: 'Min Season Number',
                    field: 'MinSeason',
                    headerSort: false,
                    hozAlign: 'left',
                    vertAlign: 'middle',
                    formatter: function (cell) {
                        const item = cell.getRow().getData();
                        const maxAttr = item.NumSeasons ? `max="${item.NumSeasons}"` : '';
                        const valAttr = (item.MinSeason !== undefined && item.MinSeason !== -1) ? `value="${item.MinSeason}"` : '';

                        const wrapper = document.createElement('div');
                        wrapper.style.width = '100%';
                        wrapper.innerHTML = `<input is="emby-input" type="number" class="seriesfilter-minseason" min="1" ${maxAttr} ${valAttr} style="width: 100%; margin: 0;" placeholder="Min Season" />`;

                        const input = wrapper.querySelector('input');
                        input.addEventListener('change', function () {
                            const parsed = parseInt(input.value, 10);
                            item.MinSeason = isNaN(parsed) ? -1 : parsed;
                            onItemChanged(item, 'MinSeason');
                        });

                        return wrapper;
                    }
                },
                {
                    title: 'Max Season Number',
                    field: 'MaxSeason',
                    headerSort: false,
                    hozAlign: 'left',
                    vertAlign: 'middle',
                    formatter: function (cell) {
                        const item = cell.getRow().getData();
                        const maxAttr = item.NumSeasons ? `max="${item.NumSeasons}"` : '';
                        const valAttr = (item.MaxSeason !== undefined && item.MaxSeason !== -1) ? `value="${item.MaxSeason}"` : '';

                        const wrapper = document.createElement('div');
                        wrapper.style.width = '100%';
                        wrapper.innerHTML = `<input is="emby-input" type="number" class="seriesfilter-maxseason" min="1" ${maxAttr} ${valAttr} style="width: 100%; margin: 0;" placeholder="Max Season" />`;

                        const input = wrapper.querySelector('input');
                        input.addEventListener('change', function () {
                            const parsed = parseInt(input.value, 10);
                            item.MaxSeason = isNaN(parsed) ? -1 : parsed;
                            onItemChanged(item, 'MaxSeason');
                        });

                        return wrapper;
                    }
                }
            ];
        }

        onItemChanged(item, fieldName) {
            this.saveSeriesFilterItem(item);
        }

        load() {
            const columns = this.getSeriesFilterTabulatorColumns();

            if (!this.table) {
                this.table = Helpers.loadTabulatorTable(
                    this.view,
                    this.options.baseId,
                    this.options.baseUrl,
                    columns,
                    null,
                    this.options.tableOptions
                );
            } else {
                this.table.setColumns(columns);
                this.table.setData();
            }
        }

        destroy() {
            if (this.table) {
                this.table.destroy();
                this.table = null;
            }
            this.container.innerHTML = '';
        }
    }

    return SeriesFilter;
});
