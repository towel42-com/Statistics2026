define([
    'mainTabsManager',
    '/Statistics2026/Asset?file=Pages/AdminPages/AdminHelpers.js',
    '/Statistics2026/Asset?file=Pages/Helpers.js'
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
            view.addEventListener('viewshow', function (e) {
                Helpers.initTabSystem(view, AdminHelpers.getTabHierarchy, Dashboard.getConfigurationPageUrl);
            });

            view.addEventListener('viewhide', function (e) {

            });

            view.addEventListener('viewdestroy', function (e) {

            });

            loadPage(view);
        }
    }
);