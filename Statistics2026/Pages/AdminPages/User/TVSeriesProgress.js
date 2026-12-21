define([
    'mainTabsManager',
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_AdminPages_AdminHelpers.js' }),
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_Helpers.js' }),
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_TVProgress.js' })
],
    function (mainTabsManager, AdminHelpers, Helpers, TVProgress) {
        `use strict`;

        return function (view, params) {
            /** @type {any} */
            let tvProgress = null;

            view.addEventListener('viewshow', async function (e) {
                await Helpers.initTabSystem(view, AdminHelpers.getTabHierarchy);

                let configValid = await Helpers.CheckForValidConfig();
                if (!configValid) {
                    view.querySelector(`#lastRunInfo`).style.display = 'none';
                    Dashboard.hideLoadingMsg();
                    return;
                }

                Helpers.insertGetLastRunInfo(view, ['UserAnalysis', 'UserWatchDataAnalysis'], 'lastRunInfo');
                Helpers.loadUsers(view, `#selectUser_TVSeriesProgress`, loadData);
            });

            view.addEventListener('viewhide', function (e) {

            });

            view.addEventListener('viewdestroy', function (e) {
                if (tvProgress) {
                    tvProgress.destroy();
                    tvProgress = null;
                }
            });

            view.querySelector('#selectUser_TVSeriesProgress').addEventListener(`change`, /** @this {HTMLSelectElement} */function () {
                const userId = this.options[this.selectedIndex].value;
                Helpers.setAdminPagesSelectedUserId(userId);
                loadData(view, userId);
            });

            async function loadData(view, userId) {
                ApiClient.getUser(userId).then(function (user) {
                    if (!tvProgress) {
                        tvProgress = new TVProgress(view);
                    }
                    tvProgress.load(user.Name);
                });
            }
        }
    }
);
