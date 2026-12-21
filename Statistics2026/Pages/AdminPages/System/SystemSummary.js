define([
    'mainTabsManager',
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_AdminPages_AdminHelpers.js' }),
    ApiClient.getUrl('web/configurationpage', { name: 'Statistics2026_Pages_Helpers.js' })
],
    function (mainTabsManager, AdminHelpers, Helpers) {
        'use strict';

        window.MyPluginHelpers = Helpers;

        const lastRunArray = ['All'];

        async function loadStats(view) {
            Dashboard.showLoadingMsg();

            let configValid = await Helpers.CheckForValidConfig();
            if (!configValid) {
                view.querySelector(`#lastRunInfo`).style.display = 'none';
                Dashboard.hideLoadingMsg();
                return;
            }

            var pendingPromises = [];

            Helpers.insertGetLastRunInfo(view, lastRunArray, 'lastRunInfo');

            var userInfo = '';
            userInfo += Helpers.getSummaryInfo(view, 'most_active_users', { promises: pendingPromises });
            userInfo += Helpers.getSummaryInfo(view, 'user_count', { promises: pendingPromises });
            view.querySelector('#userInfo').innerHTML = (userInfo);

            var mediaInfo = '';
            mediaInfo += Helpers.getSummaryInfo(view, 'codec_summary');
            mediaInfo += Helpers.getSummaryInfo(view, 'resolution_summary', { promises: pendingPromises });
            mediaInfo += Helpers.getSummaryInfo(view, 'dvprofile_summary', { promises: pendingPromises });
            mediaInfo += Helpers.getSummaryInfo(view, 'subtitlecodec_summary', { promises: pendingPromises });
            view.querySelector('#mediaInfo').innerHTML = mediaInfo;

            Promise.allSettled(pendingPromises).finally(() => {
                Dashboard.hideLoadingMsg();
            });
        }


        return function (view, params) {
            view.addEventListener('viewshow', async function (e) {
                await Helpers.initTabSystem(view, AdminHelpers.getTabHierarchy);
            });

            view.addEventListener('viewhide', function (e) {

            });

            view.addEventListener('viewdestroy', function (e) {

            });

            loadStats(view);
       }
    }
);