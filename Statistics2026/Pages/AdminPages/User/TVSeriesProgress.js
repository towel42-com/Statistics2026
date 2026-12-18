define([
    'mainTabsManager',
    '/Statistics2026/Asset?file=Pages/AdminPages/AdminHelpers.js',
    '/Statistics2026/Asset?file=Pages/Helpers.js',
    '/Statistics2026/Asset?file=Pages/TVProgress.js'
],
    function (mainTabsManager, AdminHelpers, Helpers, TVProgress) {
        `use strict`;

        return function (view, params) {
            /** @type {any} */
            let tvProgress = null;

            view.addEventListener('viewshow', async function (e) {
                Helpers.initTabSystem(view, AdminHelpers.getTabHierarchy, Dashboard.getConfigurationPageUrl);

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
