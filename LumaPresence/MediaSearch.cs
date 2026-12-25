using System;
using System.Collections.Generic;
using System.Globalization;

namespace LumaPresence
{
    /// <summary>One search hit from any of the public catalogues.</summary>
    internal class MediaItem
    {
        public string Title = "";
        public string Subtitle = "";
        public string Year = "";
        public string Rating = "";
        public string ImageUrl = "";
        public string PageUrl = "";
        public string Source = "";
        public string Kind = "";
        public string Description = "";
        public string Platform = "";
        public string SessionLabel = "";
        public int SuggestedActivityType = -1;

        public string DisplayLine
        {
            get
            {
                string line = Title;

                if (!string.IsNullOrEmpty(Year))
                    line += "  (" + Year + ")";

                if (!string.IsNullOrEmpty(Kind))
                    line += "  -  " + Kind;

                if (!string.IsNullOrEmpty(Rating))
                    line += "  -  " + Rating;

                return line;
            }
        }

        /// <summary>Fills the placeholders used by the customisable templates.</summary>
        public string Fill(string template)
        {
            if (string.IsNullOrEmpty(template))
                return "";

            string text = template;

            text = Replace(text, "{title}", Title);
            text = Replace(text, "{subtitle}", Subtitle);
            text = Replace(text, "{year}", Year);
            text = Replace(text, "{rating}", Rating);
            text = Replace(text, "{source}", Source);
            text = Replace(text, "{kind}", Kind);
            text = Replace(text, "{url}", PageUrl);

            // Tidy up leftovers such as "Title ()" when a field was empty.
            text = text.Replace("()", "").Replace("[]", "");

            while (text.Contains("  "))
                text = text.Replace("  ", " ");

            return text.Trim().Trim('-', '\u00B7').Trim();
        }

        private static string Replace(string text, string token, string value)
        {
            return text.Replace(token, value == null ? "" : value);
        }
    }

    internal enum MediaCategory
    {
        FilmsAndTv,
        TvShows,
        Anime,
        Manga,
        VisualNovels,
        Music
    }

    /// <summary>
    /// Metadata lookup against public, key-free endpoints:
    /// IMDb suggestions, TVmaze, Jikan (MyAnimeList), VNDB Kana API and the iTunes catalogue.
    /// An optional TMDB key can be supplied for richer film data, but nothing here requires it.
    /// </summary>
    internal static class MediaSearch
    {
        public static string OptionalTmdbKey = "";

        // Small result cache: typing the same title again, or editing it back, costs no network call.
        private const int CacheLimit = 96;
        private static readonly TimeSpan CacheLife = TimeSpan.FromMinutes(5);
        private static readonly Dictionary<string, CacheEntry> cache = new Dictionary<string, CacheEntry>(StringComparer.OrdinalIgnoreCase);
        private static readonly object cacheGate = new object();

        private sealed class CacheEntry
        {
            public List<MediaItem> Items;
            public DateTime CreatedUtc;
        }

        public static List<MediaItem> Search(MediaCategory category, string query)
        {
            if (string.IsNullOrEmpty(query) || query.Trim().Length == 0)
                return new List<MediaItem>();

            string trimmed = query.Trim();
            string key = ((int)category).ToString(CultureInfo.InvariantCulture) + "|" + trimmed.ToLowerInvariant();

            lock (cacheGate)
            {
                CacheEntry cached;
                if (cache.TryGetValue(key, out cached) && DateTime.UtcNow - cached.CreatedUtc < CacheLife)
                    return cached.Items;
            }

            List<MediaItem> results;

            switch (category)
            {
                case MediaCategory.FilmsAndTv:
                    results = SearchImdb(trimmed);
                    break;
                case MediaCategory.TvShows:
                    results = SearchTvMaze(trimmed);
                    break;
                case MediaCategory.Anime:
                    results = SearchJikan(trimmed, "anime");
                    break;
                case MediaCategory.Manga:
                    results = SearchJikan(trimmed, "manga");
                    break;
                case MediaCategory.VisualNovels:
                    results = SearchVndb(trimmed);
                    break;
                case MediaCategory.Music:
                    results = SearchItunes(trimmed);
                    break;
                default:
                    results = new List<MediaItem>();
                    break;
            }

            lock (cacheGate)
            {
                if (cache.Count >= CacheLimit)
                    cache.Clear();

                CacheEntry entry = new CacheEntry();
                entry.Items = results ?? new List<MediaItem>();
                entry.CreatedUtc = DateTime.UtcNow;
                cache[key] = entry;
            }

            return results ?? new List<MediaItem>();
        }

        /// <summary>
        /// Searches several catalogues at once and interleaves the results, so typing
        /// "steins gate" finds the anime, the visual novel and the film listing together.
        /// </summary>
        public static List<MediaItem> SearchEverything(string query, int max)
        {
            List<MediaItem> merged = new List<MediaItem>();

            if (string.IsNullOrEmpty(query) || query.Trim().Length < 2)
                return merged;

            MediaCategory[] categories =
            {
                MediaCategory.FilmsAndTv,
                MediaCategory.Anime,
                MediaCategory.VisualNovels
            };

            List<Lookup> lookups = new List<Lookup>();
            int remaining = categories.Length;
            System.Threading.ManualResetEvent done = new System.Threading.ManualResetEvent(false);

            foreach (MediaCategory category in categories)
            {
                Lookup lookup = new Lookup();
                lookup.Category = category;
                lookup.Query = query;
                lookups.Add(lookup);

                System.Threading.ThreadPool.QueueUserWorkItem(delegate(object state)
                {
                    Lookup work = (Lookup)state;
                    try { work.Run(); }
                    catch { }
                    if (System.Threading.Interlocked.Decrement(ref remaining) == 0)
                    {
                        try { done.Set(); } catch { }
                    }
                }, lookup);
            }

            // Wait for all catalogues, but never longer than a few seconds.
            done.WaitOne(4000);
            try { done.Close(); } catch { }

            // Take one result from each source in turn so no single catalogue dominates.
            int index = 0;
            bool addedSomething = true;

            while (addedSomething && merged.Count < max)
            {
                addedSomething = false;

                foreach (Lookup lookup in lookups)
                {
                    if (lookup.Results.Count <= index)
                        continue;

                    MediaItem candidate = lookup.Results[index];
                    addedSomething = true;

                    if (!AlreadyPresent(merged, candidate))
                        merged.Add(candidate);

                    if (merged.Count >= max)
                        break;
                }

                index++;
            }

            return merged;
        }

        /// <summary>Search used by the type ahead suggestions. Source 0 means "everything".</summary>
        public static List<MediaItem> Suggest(int source, string query, int max)
        {
            List<MediaItem> results = source <= 0
                ? SearchEverything(query, max)
                : Search((MediaCategory)(source - 1), query);

            if (results.Count > max)
                results = results.GetRange(0, max);

            return results;
        }

        private static bool AlreadyPresent(List<MediaItem> list, MediaItem candidate)
        {
            foreach (MediaItem item in list)
            {
                if (string.Equals(item.Title, candidate.Title, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(item.Year, candidate.Year, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        /// <summary>One background catalogue lookup.</summary>
        private class Lookup
        {
            public MediaCategory Category;
            public string Query = "";
            public List<MediaItem> Results = new List<MediaItem>();

            public void Run()
            {
                try
                {
                    Results = Search(Category, Query);
                }
                catch
                {
                    Results = new List<MediaItem>();
                }
            }
        }

        // ---------- IMDb (free suggestion endpoint, also used by imdb.com itself) ----------

        private static List<MediaItem> SearchImdb(string query)
        {
            List<MediaItem> results = new List<MediaItem>();

            string trimmed = query.Trim();
            string first = char.ToLowerInvariant(trimmed[0]).ToString(CultureInfo.InvariantCulture);
            string url = "https://v3.sg.media-imdb.com/suggestion/" + first + "/" + Net.Escape(trimmed) + ".json?includeVideos=0";

            Dictionary<string, object> root = Json.ParseObject(Net.GetString(url));
            List<object> hits = Json.Arr(Json.Get(root, "d"));

            if (hits == null)
                return results;

            foreach (object hit in hits)
            {
                Dictionary<string, object> entry = Json.Obj(hit);
                if (entry == null)
                    continue;

                string id = Json.Str(entry, "id");
                if (!id.StartsWith("tt", StringComparison.OrdinalIgnoreCase))
                    continue; // people and companies also show up here

                MediaItem item = new MediaItem();
                item.Title = Json.Str(entry, "l");
                item.Year = Json.Str(entry, "y");
                item.Kind = PrettyImdbKind(Json.Str(entry, "qid"), Json.Str(entry, "q"));
                item.Subtitle = Json.Str(entry, "s");
                item.ImageUrl = Json.PathStr(entry, "i", "imageUrl");
                item.PageUrl = "https://www.imdb.com/title/" + id + "/";
                item.Source = "IMDb";

                results.Add(item);
            }

            EnrichWithTmdb(results);
            return results;
        }

        private static string PrettyImdbKind(string qid, string fallback)
        {
            string value = string.IsNullOrEmpty(qid) ? fallback : qid;

            switch (value)
            {
                case "movie": return "Film";
                case "tvSeries": return "TV series";
                case "tvMiniSeries": return "Mini series";
                case "tvMovie": return "TV film";
                case "tvEpisode": return "Episode";
                case "tvSpecial": return "TV special";
                case "video": return "Video";
                case "videoGame": return "Game";
                case "short": return "Short";
                default: return string.IsNullOrEmpty(value) ? "" : value;
            }
        }

        /// <summary>Adds TMDB ratings when the user has chosen to supply an optional key.</summary>
        private static void EnrichWithTmdb(List<MediaItem> items)
        {
            if (string.IsNullOrEmpty(OptionalTmdbKey) || items.Count == 0)
                return;

            foreach (MediaItem item in items)
            {
                try
                {
                    string url = "https://api.themoviedb.org/3/search/multi?api_key=" + Net.Escape(OptionalTmdbKey)
                        + "&query=" + Net.Escape(item.Title);

                    Dictionary<string, object> root = Json.ParseObject(Net.GetString(url));
                    List<object> hits = Json.Arr(Json.Get(root, "results"));

                    if (hits == null || hits.Count == 0)
                        continue;

                    Dictionary<string, object> best = Json.Obj(hits[0]);
                    double score = Json.Num(best, "vote_average");

                    if (score > 0)
                        item.Rating = score.ToString("0.0", CultureInfo.InvariantCulture) + "/10 TMDB";

                    string poster = Json.Str(best, "poster_path");
                    if (!string.IsNullOrEmpty(poster))
                        item.ImageUrl = "https://image.tmdb.org/t/p/w500" + poster;
                }
                catch
                {
                    // Optional extra - never let it break the main result list.
                }
            }
        }

        // ---------- TVmaze ----------

        private static List<MediaItem> SearchTvMaze(string query)
        {
            List<MediaItem> results = new List<MediaItem>();

            string url = "https://api.tvmaze.com/search/shows?q=" + Net.Escape(query);
            List<object> hits = Json.Arr(Json.Parse(Net.GetString(url)));

            if (hits == null)
                return results;

            foreach (object hit in hits)
            {
                Dictionary<string, object> wrapper = Json.Obj(hit);
                Dictionary<string, object> show = Json.Obj(Json.Get(wrapper, "show"));

                if (show == null)
                    continue;

                MediaItem item = new MediaItem();
                item.Title = Json.Str(show, "name");
                item.Year = FirstFour(Json.Str(show, "premiered"));
                item.Kind = Json.Str(show, "type");
                item.ImageUrl = Json.PathStr(show, "image", "original");
                item.PageUrl = Json.Str(show, "url");
                item.Source = "TVmaze";
                item.Description = StripHtml(Json.Str(show, "summary"));

                double rating = Json.Num(Json.Obj(Json.Get(show, "rating")), "average");
                if (rating > 0)
                    item.Rating = rating.ToString("0.0", CultureInfo.InvariantCulture) + "/10";

                string network = Json.PathStr(show, "network", "name");
                item.Subtitle = string.IsNullOrEmpty(network) ? item.Kind : network;

                results.Add(item);
            }

            return results;
        }

        // ---------- Jikan (MyAnimeList mirror, no key needed) ----------

        private static List<MediaItem> SearchJikan(string query, string type)
        {
            List<MediaItem> results = new List<MediaItem>();

            string url = "https://api.jikan.moe/v4/" + type + "?q=" + Net.Escape(query) + "&limit=12&sfw=true";
            Dictionary<string, object> root = Json.ParseObject(Net.GetString(url));
            List<object> hits = Json.Arr(Json.Get(root, "data"));

            if (hits == null)
                return results;

            foreach (object hit in hits)
            {
                Dictionary<string, object> entry = Json.Obj(hit);
                if (entry == null)
                    continue;

                MediaItem item = new MediaItem();
                item.Title = Json.Str(entry, "title_english");

                if (string.IsNullOrEmpty(item.Title))
                    item.Title = Json.Str(entry, "title");

                item.Kind = Json.Str(entry, "type");
                item.PageUrl = Json.Str(entry, "url");
                item.ImageUrl = Json.PathStr(entry, "images", "jpg", "large_image_url");

                if (string.IsNullOrEmpty(item.ImageUrl))
                    item.ImageUrl = Json.PathStr(entry, "images", "jpg", "image_url");

                item.Source = type == "manga" ? "MyAnimeList" : "MyAnimeList";
                item.Description = Json.Str(entry, "synopsis");

                double score = Json.Num(entry, "score");
                if (score > 0)
                    item.Rating = score.ToString("0.0", CultureInfo.InvariantCulture) + "/10";

                item.Year = Json.Int(entry, "year") > 0
                    ? Json.Int(entry, "year").ToString(CultureInfo.InvariantCulture)
                    : FirstFour(Json.PathStr(entry, "aired", "from"));

                int episodes = Json.Int(entry, "episodes");
                int chapters = Json.Int(entry, "chapters");

                if (episodes > 0)
                    item.Subtitle = episodes + " episodes";
                else if (chapters > 0)
                    item.Subtitle = chapters + " chapters";
                else
                    item.Subtitle = item.Kind;

                results.Add(item);
            }

            return results;
        }

        // ---------- VNDB (Kana API, no key needed) ----------

        private static List<MediaItem> SearchVndb(string query)
        {
            List<MediaItem> results = new List<MediaItem>();

            Dictionary<string, object> request = new Dictionary<string, object>();
            request["filters"] = new List<object> { "search", "=", query.Trim() };
            request["fields"] = "id, title, alttitle, released, rating, votecount, image.url, description, developers.name";
            request["results"] = 12d;
            request["sort"] = "searchrank";

            string response = Net.PostJson("https://api.vndb.org/kana/vn", Json.Serialize(request));
            Dictionary<string, object> root = Json.ParseObject(response);
            List<object> hits = Json.Arr(Json.Get(root, "results"));

            if (hits == null)
                return results;

            foreach (object hit in hits)
            {
                Dictionary<string, object> entry = Json.Obj(hit);
                if (entry == null)
                    continue;

                MediaItem item = new MediaItem();
                item.Title = Json.Str(entry, "title");
                item.Subtitle = Json.Str(entry, "alttitle");
                item.Year = FirstFour(Json.Str(entry, "released"));
                item.ImageUrl = Json.PathStr(entry, "image", "url");
                item.PageUrl = "https://vndb.org/" + Json.Str(entry, "id");
                item.Source = "VNDB";
                item.Kind = "Visual novel";
                item.Description = Json.Str(entry, "description");

                double rating = Json.Num(entry, "rating");
                if (rating > 0)
                    item.Rating = (rating / 10d).ToString("0.0", CultureInfo.InvariantCulture) + "/10";

                List<object> developers = Json.Arr(Json.Get(entry, "developers"));
                if (developers != null && developers.Count > 0)
                {
                    string developer = Json.Str(Json.Obj(developers[0]), "name");
                    if (!string.IsNullOrEmpty(developer))
                        item.Subtitle = developer;
                }

                results.Add(item);
            }

            return results;
        }

        // ---------- iTunes catalogue (music) ----------

        private static List<MediaItem> SearchItunes(string query)
        {
            List<MediaItem> results = new List<MediaItem>();

            string url = "https://itunes.apple.com/search?term=" + Net.Escape(query) + "&entity=album&limit=12";
            Dictionary<string, object> root = Json.ParseObject(Net.GetString(url));
            List<object> hits = Json.Arr(Json.Get(root, "results"));

            if (hits == null)
                return results;

            foreach (object hit in hits)
            {
                Dictionary<string, object> entry = Json.Obj(hit);
                if (entry == null)
                    continue;

                MediaItem item = new MediaItem();
                item.Title = Json.Str(entry, "collectionName");
                item.Subtitle = Json.Str(entry, "artistName");
                item.Year = FirstFour(Json.Str(entry, "releaseDate"));
                item.PageUrl = Json.Str(entry, "collectionViewUrl");
                item.Kind = "Album";
                item.Source = "Apple Music";

                string art = Json.Str(entry, "artworkUrl100");
                item.ImageUrl = string.IsNullOrEmpty(art) ? "" : art.Replace("100x100bb", "600x600bb");

                results.Add(item);
            }

            return results;
        }

        // ---------- helpers ----------

        private static string FirstFour(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length < 4)
                return "";

            return text.Substring(0, 4);
        }

        private static string StripHtml(string html)
        {
            if (string.IsNullOrEmpty(html))
                return "";

            return System.Text.RegularExpressions.Regex.Replace(html, "<.*?>", string.Empty).Trim();
        }
    }
}
