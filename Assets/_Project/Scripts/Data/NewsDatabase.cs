using System;
using System.Collections.Generic;
using StockSim.Core.Market;
using StockSim.Core.News;
using UnityEngine;

namespace StockSim.Data
{
    [Serializable]
    public sealed class NewsEntry
    {
        [SerializeField] private string newsId;
        [SerializeField] private string headline;
        [SerializeField, TextArea(3, 5)] private string body;
        [SerializeField] private NewsType newsType;
        [SerializeField] private List<MarketSector> positiveSectors = new List<MarketSector>();
        [SerializeField] private List<MarketSector> negativeSectors = new List<MarketSector>();

        public string NewsId => newsId;
        public string Headline => headline;
        public string Body => body;
        public NewsType NewsType => newsType;
        public IReadOnlyList<MarketSector> PositiveSectors => positiveSectors;
        public IReadOnlyList<MarketSector> NegativeSectors => negativeSectors;

        public NewsEntry(
            string newsId,
            string headline,
            string body,
            NewsType newsType,
            List<MarketSector> positiveSectors,
            List<MarketSector> negativeSectors)
        {
            this.newsId = newsId;
            this.headline = headline;
            this.body = body;
            this.newsType = newsType;
            this.positiveSectors = positiveSectors ?? new List<MarketSector>();
            this.negativeSectors = negativeSectors ?? new List<MarketSector>();
        }

        public NewsEntryData ToCoreData()
        {
            return new NewsEntryData(newsId, headline, body, newsType, positiveSectors, negativeSectors);
        }
    }

    [CreateAssetMenu(fileName = "NewsDatabase", menuName = "StockSim/Data/News Database")]
    public sealed class NewsDatabase : ScriptableObject
    {
        [SerializeField] private List<NewsEntry> morningNews = new List<NewsEntry>();
        [SerializeField] private List<NewsEntry> breakingNews = new List<NewsEntry>();

        public IReadOnlyList<NewsEntry> MorningNews => morningNews;
        public IReadOnlyList<NewsEntry> BreakingNews => breakingNews;

        public void SetEntries(List<NewsEntry> morning, List<NewsEntry> breaking)
        {
            morningNews = morning ?? new List<NewsEntry>();
            breakingNews = breaking ?? new List<NewsEntry>();
        }

        public List<NewsEntryData> ToCoreMorningEntries()
        {
            var result = new List<NewsEntryData>(morningNews.Count);
            for (int i = 0; i < morningNews.Count; i++)
            {
                if (morningNews[i] != null) result.Add(morningNews[i].ToCoreData());
            }
            return result;
        }

        public List<NewsEntryData> ToCoreBreakingEntries()
        {
            var result = new List<NewsEntryData>(breakingNews.Count);
            for (int i = 0; i < breakingNews.Count; i++)
            {
                if (breakingNews[i] != null) result.Add(breakingNews[i].ToCoreData());
            }
            return result;
        }
    }
}
