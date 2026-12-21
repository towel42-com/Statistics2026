This project all started with my DV profiles not working properly and I wanted a simple way to find media that used DV Profile 5 so they could be replaced/repaired.

What it turned into, is essentially a modern implementation of the statistics plugin.  A lot of the ideas came directly from that.

# Highlights

- Uses emby theme's classes for all html. No custom colors at all.  
- Should allow better visual integration into servers running a theme
- Uses a sqlite database for storing information, and a xml config file for settings only
- Both are stored in the plugins/configuration directory, this way they are backed up
- Has both administrative statistics as well as user statistics (available to non administrators)
- Tabbed interface (and sub tabbed)
- Tables are sortable, resizeable, filterable, as well as movable (sort and order remembered session to session)
- Analysis Tasks are broken down in to smaller steps. 
    - Runtime and server usage allows it to be run nightly
    - I have mine run at 1am and have had no issues at all
- Analysis is reported in 3 forms
    - Cards with individual data - Such as Largest Movie, or Highest Rated TV Show.  You can click on the show/episode/movie listed to go to the video on the server.
        - If there is a tie, only one is shown.
    - Cards with a list of data - Most Watched Movies.  
        - If there is a tie in the list, each item is shown.  Each item in the list is clickable
    -  Reports with multiple columns of data, such as your collections, movies or tv shows.  Each column can have an item that clicks back to the server
- Non-administrative users also have reports.
    
- Fully opensource, available at [https://github.com/towel42-com/Statistics2026](https://github.com/towel42-com/Statistics2026)
![alt text](https://raw.githubusercontent.com/towel42-com/Statistics2026/trunk/Statistics2026/Resources/thumb.png)

Ideally bugs should be reported to the [https://github.com/towel42-com/Statistics2026/issues](https://github.com/towel42-com/Statistics2026/issues), bugs filed to the main plugin page on the emby community website will also be tracked.

# Play Count/Time watched
The plugin also tracks what users played what media.  Initially, rather than starting at zero, the initial play time is determined by PlayCount*RunTime on each video.
However that often creates problems, due to the way that Emby treats playcount.  Everytime the user pauses and then hits play, the playcount is incremented.  I have found that
espicially with kids, who may play/pause/play multiple times in each sitting, the initial runtime can be overstated. I added the ability to divide the playcount ([See Admin Settings](#settings-here).
Once the initial play time has been computed, the plugin adds the actual runtime when a user plays a video.

# Pages
Each page has tabs and sub tabs at the top of the page.

# Admin Pages
These pages are only available to Administrators.  To access them, the main page is available under the Advanced section of the App Settings page

## Overview Section
### Summary Page
Gives an overall summary of the users and media on the server.

- List of most active users
- Number of users
- Media Codec break down
- Media Resolution break down
- Dolby Vision Profiles break down
- Subtitle Codec break down

### System Status
Reports on the status of the Statistics system.  When each analysis was last run, and the reason it was run.  It also reports on the version user and its build date.
The Database status is also reported, as well as the state of each of the major groupings of database tables.

### Settings
Here is where you can set global system wide settings.
- Disable Out of Date Checks? When the system starts, or when media is added a check is run to see if the analysis is out of date.  If it is, the appropriate tasks are automatically run.
- Show Debug Info? and Show Diagnostic info? are only available when the debug log is enabled.
   - Show Debug Info? Added more information to various pages.  Often helpful when reporting a bug
   - Show Diagnostic info? Even more information on various Pages
- Show last run info? Each page will list the dates the last time the analysis engines were run that are used on that page
- Reset Play Count - Intial play count is computed using each videos (PlayCount/Play Count Divider)*RunTime.  If the playcount reported for a video is less than the divider, than a 1 is used. 
    - If you are not happy with the initial results, you can change the divider and re-run the initial analysis by clicking reset play count
    - If you click Reset Play Count? all "actual" play time is lost
    - Play Count Divider - Used during the computation of the initial play time
- Reset Database State? There are times when the database appears to be in an invalid state preventing the viewing of pages.
    - Clicking this recomputes the state
- For the summary page's most active users, how many to show?
- Show non-HEVC/Unknown Dolby vision profiles? When enabled, all known DV profiles as well as unknown ones are listed, with a zero if none found.
- Show all resolutions? When enabled, all known resolutions will be listed with a zero if not found

## Movie Section

### Movie Summary Page
- Total Movies
- Total collections
- Total Movie Studios
- Number of Missing Movies from Collections
- Movie Genre Analysis - Lists the total number of movie genres and how many movies in each genre.  You can click each genre and go to the Emby page for it.
- Movie Actors Analysis - Lists the total number of movie actors, as well as how many movies each actor is in
- Movie Ratings - Lists from 10 starts downto 0 stars in 1/2 star increments, how many movies are in each bucket.
- Largest Movie, Longest Movie
- Smallest Movie, Shortest Movie
- Highest Rated Movie, Lowest Rated Movie
- Highest Bitrate Movie, Lowest Bitrate Movie
- First Movie Added to Sever, Latest Movie Added to server
- Oldest Movie Premiere, Latest Movie Premiere
- Least/Most Watched Movies - 
    - For each movie, for each user, the average time watching a movie.  
    - If a 60 minute movie has been watched by 3 users, and you have 10 users.  Thats 18 minutes per user.
    
### Collections
- A table of collections on the server, as including the collection progress.  
    - You can filter on the name of the collection.
    - The progress represents how many of the movies out of the collection have been added to the server
        - The count will be 100% for all non-TMDB collections
    - On this page, you are setting up the system defaults for the collection filter.  All administrators use the same filters here.

### Movies
- A table of movies on the server (or missing from the server)
- Movies can be filtered by "On Server", "Missing" or "All"
    - A movie is considered missing, if a collection references that movie and it is not on the server
- Movies on the server have the following columns
    - Name (filterable)
    - Collection - List of collections the movie belongs To
    - Premiere Date - The date the movie premiered
    - Resolution (filterable)
    - Codec (filterable)
    - Dolby Vision Profile (filterable)
    - Subtitle Codec (filterable)
    - Streaming provider - Uses a combination of [https://www.themoviedb.org/](https://www.themoviedb.org/) and [https://www.justwatch.com/](https://www.justwatch.com/) to determine available streaming providers for the Movie
    - Location on server - (filterable)
- Missing Movies have the following columns 
    - Name (filterable)
    - Collection - List of collections the movie belongs To
    - Premiere Date - The date the movie premiered - Color coded based on how long its been since the premiere
    - Streaming provider - Uses a combination of [https://www.themoviedb.org/](https://www.themoviedb.org/) and [https://www.justwatch.com/](https://www.justwatch.com/) to determine available streaming providers for the Movie
    - Search Locations - See Movie settings
- All movies combines both sets of columns

### Settings
- Search for Missing
    - How many days after the premiere date before a Movie should be shown as missing?  A movie often is unavailable for several days (if not months) after the release date. If it is before that number of days after the premiere, the movie is not considered missing.
    - Show Search themoviedb.org - If enable always show the search themoviedb.org in the search column
    - Show Filtered Missing Summaries - You can filter what movies/collections to show in the missing report.  Often a movie simply isn't available, so there is no point in reporting it as missing.
        - In the movie report on missing movies, if this option is enabled filtered movies or collections are not reported
- URLS to search for missing Movies
    - You can add custom rows for the search column for missing Movies
    - Each row uses the "email descriptive" format of ```Descriptive Name <url>```
    - If no Descriptive name is given, the text is assumed to be the url.
    - The URL can contain the following fields
        - {key} is replaced with the search key
            - For movies, {key} replaced with the movie name and year
            - For TV Episodes, {key} replaced with the series name followed by the season, episode and year
        - {name} is replaced with the name of the series or movie
        - {season} is replaced with SXX for the season
        - {episode} is replaced with EXX for the episode
        - {year} is replaced with the 4 digit year
    - Example: Google <https://www.google.com/search?q={key}>
    - On this page, you are setting up the system defaults for the series filter.  All administrators use the same filters here.
- Always show JustWatch.com? - For the list of streaming providers show justwatch.com as an option
- How many streaming providers to show?
    - Streaming providers shown is based on the client IP address
- Missing Movies and Collection filter
    - You can add multiple filters to limit what is shown as Missing
    - Each line is a regular expression. Unless you use ^ or $ in the regular expression, any portion of the name can match
    
#### Media Report settings
- Show images in tables and reports? If you wish a more compressed view of the results, turn this off.  The data will still be clickable.
- Number of watched Movies to List: For the most and least watched movies, how many to list?
- Number of tied movies to list:  If a least or most watched movie has 50 movies with the same average watch time, how many to show?
- Number of Genres to report on
- Number of Actors to report on

## TV Shows Section

### Series Summary Page
- Total TV Series
- Total TV Networks and Studios
- Number of Missing Episodes
- TV Genre Analysis - Lists the total number of TV genres and how many TV series in each genre.  You can click each genre and go to the Emby page for it.
- TV Actors Analysis - Lists the total number of TV actors, as well as how many series each actor is in
- TV Ratings - Lists from 10 starts downto 0 stars in 1/2 star increments, how many TV episodes are in each bucket.
- Largest TV Series, Longest TV Series
- Highest Rated TV Series, Lowest Rated TV Series
- Highest Bitrate TV Series, Lowest Bitrate TV Series
- First TV Series Added to Sever, Latest TV Series Added to server
- Oldest TV Series Premiere, Latest TV Series Premiere
- Least/Most Watched TV Shows - 
    - For each TV Show, for each user, the average time spent watching a TV show
    - If a 10 season TV series, with 10 episodes each of 22 minutes has been watched by 1 users, and you have 10 users.  Thats 220 minutes per user.
  
### Episode Summary Page
- Total TV Episodes
- Total TV Networds and Studios
- TV Epsiode Genre Analysis - Lists the total number of TV genres and how many episodes in each genre.  You can click each genre and go to the Emby page for it.
- TV Episode Actors Analysis - Lists the total number of TV actors, as well as how many episodes each actor is in
- First Episode Added to Sever, Latest Episode Added to server
- Oldest Episode Premiere, Latest Episode Premiere

### Series
- A table of TV Series on the server
- The following columns are available for the TV Series table
    - Name (filterable)
    - Premiere Date (of the series)
    - Episode Collection Progress - How many episodes for the series are on the server
    - Specials Collection Progress - How many Specials for the series are on the server
    - Streaming Providers
    - Location on server

### Episodes
- A table of TV episodes on the server
- TV Episodes can be filtered by "On Server", "Missing" or "All"
    - A TV Episoded is considered missing, if a series is on the server and a particular episode is not
- TV Episodes on the server have the following columns
    - Name (filterable)
    - Series - The Series episode belongs to (filterable)
    - Premiere Date - The date the Episode premiered
    - Resolution (filterable)
    - Codec (filterable)
    - Dolby Vision Profile (filterable)
    - Subtitle Codec (filterable)
    - Streaming provider - Uses a combination of [https://www.themoviedb.org/](https://www.themoviedb.org/) and [https://www.justwatch.com/](https://www.justwatch.com/) to determine available streaming providers for the Movie
    - Location on server - (filterable)
- Missing TV Episodes have the following columns 
    - Name (filterable)
    - Series - The Series episode belongs to (filterable)
    - Premiere Date - The date the episode premiered - Color coded based on how long its been since the premiere
    - Streaming provider - Uses a combination of [https://www.themoviedb.org/](https://www.themoviedb.org/) and [https://www.justwatch.com/](https://www.justwatch.com/) to determine available streaming providers for the Movie
        - Streaming providers shown is based on the client IP address
    - Search Locations - See TV Show settings
- All movies combines both sets of columns

### Settings
- Search for Missing
    - How many days after the premiere date before a TV Episode should be shown as missing? 
    - Show Search themoviedb.org - If enable always show the search themoviedb.org in the search column
    - Show Filtered Missing Summaries - You can filter what movies/collections to show in the missing report.  Often a movie simply isn't available, so there is no point in reporting it as missing.
        - In the movie report on missing movies, if this option is enabled filtered movies or collections are not reported
    - Report on missing specials? If a Special is missing, report on it?
    - Always show JustWatch.com? - For the list of streaming providers show justwatch.com as an option
    - How many streaming providers to show?
        - Streaming providers shown is based on the client IP address
- URLS to search for missing Movies
    - You can add custom rows for the search column for missing Movies
    - Each row uses the "email descriptive" format of ```Descriptive Name <url>```
    - If no Descriptive name is given, the text is assumed to be the url.
    - The URL can contain the following fields
        - {key} is replaced with the search key
            - For movies, {key} replaced with the movie name and year
            - For TV Episodes, {key} replaced with the series name followed by the season, episode and year
        - {name} is replaced with the name of the series or movie
        - {season} is replaced with SXX for the season
        - {episode} is replaced with EXX for the episode
        - {year} is replaced with the 4 digit year
    - Example: Google <https://www.google.com/search?q={key}>
- Missing Series Filter
    - Each series is listed in a table
    - You can filter by the series name
    - For each series, you can enable tracking on the series.
    - You can also enable tracking on specials for that series.
    - You can enable tracking based on the minimum and maximum season number.
    
    - For instance, you can set it to only track the series Heartland, ignoring specials, from season 14 forward.

#### Media Report settings
- Show images in tables and reports? If you wish a more compressed view of the results, turn this off.  The data will still be clickable.
- Number of watched Shows/Episodes to List: For the most and least watched Series, how many to list?
- Number of tied TV Shows to list:  If a least or most watched TV Show has 50 movies with the same average watch time, how many to show?
- Number of Genres to report on
- Number of Actors to report on

## User Info Section
- For each of the User Info pages, you can select a user on the server
    - This will select that user on all other Pages
    
### User Info Summary page
- Total Time Watched
- Total Watchable Time 

### Movie Summary
- Total Movies available
- Total Movies Watched
- Favorite Movie years
- Favorite Movie genres
- Total Time Watching Movies
- Total Watchable Movie Time
- List of last seen Movies
- Most watched Movies

### TV Summary
- Total TV Episodes available
- Total TV Epsides watched Watched
- Total TV Series finished
- Favorite TV genres
- Total Time Watching Episodes
- Total Watchable Episode Time
- List of last seen TV Episodes
- Most watched shows

### TV Series progress
- A table that lists each tv series  what the progress is for that series.
- The columns available are
    - TV Series (filterable)
    - Progress.  Color coded based on how much of the series has been Watched
    - Score - the rating of the tv series
    - Status - Has the show ended or is it still in production?
    
### Settings
- Show Administrator user in reports? Since most admins should not watch media, and are just there for administration of the server, do not use an admin in Analysis
- Only Show Users with Connect User ID?
- Show images in tables and reports?
- How many Most Watch Shows/Episodes to Show.
- Number of tied TV Shows/Episodes to list.
- Number of genres to report on.
- How many favorite years to show.
- How many Last Seen Shows/Episodes to show

# User Pages
These pages are avalable to all users. To access them, go the the users app settings page.  Then the Statistics 2026 section.
These pages are similar (if not exactly the same) as the pages in the User Info Section of the administrator pages.  The only difference is the user is pre-selected to the logged in user.

## Summary
- Total Time Watched
- Total Watchable Time 

## Movies Section
### Movie Summary
- Total Movies for user
- Total Movies Watched
- Favorite Movie years
- Favorite Movie genres
- Total Time Watching Movies
- Total Watchable Movie Time
- List of last seen Movies
- Most watched Movies

### Collections
- A table of collections on the server, as including the collection progress.  
    - You can filter on the name of the collection.
    - The progress represents how many of the movies out of the collection have been added to the server
        - The count will be 100% for all non-TMDB collections
### Movies
- A table of movies on the server (or missing from the server)
- Movies can be filtered by "On Server", "Missing" or "All"
    - A movie is considered missing, if a collection references that movie and it is not on the server
- Movies on the server have the following columns
    - Name (filterable)
    - Collection - List of collections the movie belongs To
    - Premiere Date - The date the movie premiered
    - Resolution (filterable)
    - Codec (filterable)
    - Dolby Vision Profile (filterable)
    - Subtitle Codec (filterable)
- Missing Movies have the following columns 
    - Name (filterable)
    - Collection - List of collections the movie belongs To
    - Premiere Date - The date the movie premiered - Color coded based on how long its been since the premiere
- All movies combines both sets of columns

## TV Shows Section   
### TV Summary
- Total TV Episodes available
- Total TV Epsides watched Watched
- Total TV Series finished
- Favorite TV genres
- Total Time Watching Episodes
- Total Watchable Episode Time
- List of last seen TV Episodes
- Most watched shows

### Series
- A table of TV Series on the server
- The following columns are available for the TV Series table
    - Name (filterable)
    - Premiere Date (of the series)
    - Episode Collection Progress - How many episodes for the series are on the server
    - Specials Collection Progress - How many Specials for the series are on the server

- Total TV Episodes available
- Total TV Epsides watched Watched
- Total TV Series finished
- Favorite TV genres
- Total Time Watching Episodes
- Total Watchable Episode Time
- List of last seen TV Episodes
- Most watched shows

### Episodes
- A table of TV episodes on the server
- TV Episodes can be filtered by "On Server", "Missing" or "All"
    - A TV Episoded is considered missing, if a series is on the server and a particular episode is not
- TV Episodes on the server have the following columns
    - Name (filterable)
    - Series - The Series episode belongs to (filterable)
    - Premiere Date - The date the Episode premiered
    - Resolution (filterable)
    - Codec (filterable)
    - Dolby Vision Profile (filterable)
    - Subtitle Codec (filterable)
- Missing TV Episodes have the following columns 
    - Name (filterable)
    - Series - The Series episode belongs to (filterable)
    - Premiere Date - The date the episode premiered - Color coded based on how long its been since the premiere
- All movies combines both sets of columns

### TV Series progress
- A table that lists each tv series  what the progress is for that series.
- The columns available are
    - TV Series (filterable)
    - Progress.  Color coded based on how much of the series has been Watched
    - Score - the rating of the tv series
    - Status - Has the show ended or is it still in production?
    
## Settings Section
- Show images in tables and reports?
- How many most watched Shows/Episodes to Show
- Number of tied TV Shows/Episodes to list.
- Number of genres to report on.
- How many favorite years to show.
- How many Last Seen Shows/Episodes to show

- Use System Defaults:
    - Users can use their own collection filter, or use the one setup by the default administrators.
- Use System Defaults:
    - Users can use their own series filter, or use the one setup by the default administrators.
    