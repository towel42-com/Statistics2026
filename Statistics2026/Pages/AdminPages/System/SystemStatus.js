define([
    'mainTabsManager',
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_AdminPages_AdminHelpers.js' }),
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_Helpers.js' })
],
    function (mainTabsManager, AdminHelpers, Helpers) {
        'use strict';

        window.MyPluginHelpers = Helpers;

        async function loadPage(view) {
            Dashboard.showLoadingMsg();

            let configValid = await Helpers.CheckForValidConfig();
            if (!configValid) {
                view.querySelector(`#lastRunInfo`).style.display = 'none';
                Dashboard.hideLoadingMsg();
                return;
            }

            view.querySelector('#pageIntro').innerHTML = '<b>Status of the Statistics 2026 system</b>';
            Helpers.insertSystemStatus(view, 'lastRunInfo');
            Dashboard.hideLoadingMsg();
        }


        return function (view, params) {
            view.addEventListener('viewshow', async function (e) {
                await Helpers.initTabSystem(view, AdminHelpers.getTabHierarchy);
            });

            view.addEventListener('viewhide', function (e) {

            });

            view.addEventListener('viewdestroy', function (e) {

            });

            loadPage(view);
        }
    }
);