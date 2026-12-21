define(function () {
    function getTabHierarchy() {
        return [
            {
                id: 'summary',
                name: 'Summary',
                page: 'Statistics2026_Pages_UserPages_UserSummary',
                subTabs: [
                    { page: 'Statistics2026_Pages_UserPages_UserSummary', name: 'Summary' }
                ]
            },
            {
                id: 'movies',
                name: 'Movies',
                page: 'Statistics2026_Pages_UserPages_MovieSummary',
                subTabs: [
                    { page: 'Statistics2026_Pages_UserPages_MovieSummary', name: 'Movie Summary' },
                    { page: 'Statistics2026_Pages_UserPages_CollectionsTable', name: 'Collections' },
                    { page: 'Statistics2026_Pages_UserPages_MovieTable', name: 'Movies' },
                ]
            },
            {
                id: 'tv',
                name: 'TV Shows',
                page: 'Statistics2026_Pages_UserPages_TVSummary',
                subTabs: [
                    { page: 'Statistics2026_Pages_UserPages_TVSummary', name: 'TV Summary' },
                    { page: 'Statistics2026_Pages_UserPages_SeriesTable', name: 'Series' },
                    { page: 'Statistics2026_Pages_UserPages_EpisodeTable', name: 'Episodes' },
                    { page: 'Statistics2026_Pages_UserPages_TVSeriesProgress', name: 'TV Series Progress' },
                ]
            },
            {
                id: 'settings',
                name: 'Settings',
                page: 'Statistics2026_Pages_UserPages_UserSettings',
                subTabs: [
                    { page: 'Statistics2026_Pages_UserPages_UserSettings', name: 'Settings' }
                ]
            }
        ];
    }

    return {
        getTabHierarchy,
    };

})