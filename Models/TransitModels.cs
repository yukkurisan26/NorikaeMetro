using System;
using System.Collections.Generic;

namespace NorikaeMetro.Models
{
    public sealed class StationSuggestion
    {
        public string Name { get; set; }
        public string Line { get; set; }
        public string Prefecture { get; set; }
        public double Latitude { get; set; }
        public double Longitude { get; set; }
        public string StationCode { get; set; }

        public string DisplayLabel
        {
            get
            {
                if (!string.IsNullOrEmpty(Line)) return Name + "（" + Line + "）";
                return Name ?? "";
            }
        }
    }

    public sealed class RouteSearchQuery
    {
        public string From { get; set; } = "";
        public string To { get; set; } = "";
        public string Via { get; set; } = "";
        public DateTimeOffset DateTime { get; set; } = DateTimeOffset.Now;
        /// <summary>1=出発, 4=到着, 3=始発, 2=終電</summary>
        public int TimeType { get; set; } = 1;
        /// <summary>0=到着順, 1=乗換回数, 2=安い順</summary>
        public int SortOrder { get; set; } = 0;

        public string TimeTypeLabel
        {
            get
            {
                switch (TimeType)
                {
                    case 4: return "到着";
                    case 3: return "始発";
                    case 2: return "終電";
                    default: return "出発";
                }
            }
        }

        public string SortLabel
        {
            get
            {
                switch (SortOrder)
                {
                    case 1: return "乗換回数順";
                    case 2: return "料金が安い順";
                    default: return "到着が早い順";
                }
            }
        }

        public string SummaryLine
        {
            get
            {
                string route = From + (string.IsNullOrWhiteSpace(Via) ? "" : " → " + Via) + " → " + To;
                return route;
            }
        }

        public string ConditionLine
        {
            get
            {
                return DateTime.ToString("yyyy年MM月dd日(ddd) HH:mm") + " " + TimeTypeLabel + " ・ " + SortLabel;
            }
        }
    }

    public sealed class RouteStop
    {
        public string Name { get; set; }
        public string Time { get; set; }
    }

    public sealed class RouteLeg
    {
        public string StationName { get; set; }
        public string StationCode { get; set; }
        public string TimeText { get; set; }
        public string RailName { get; set; }
        public string Destination { get; set; }
        public string PlatformText { get; set; }
        public string DurationText { get; set; }
        public string PriceText { get; set; }
        public string LineColorHex { get; set; } = "#8CC63F";
        public bool IsFirst { get; set; }
        public bool IsLast { get; set; }
        public bool IsWalk { get; set; }
        public List<RouteStop> Stops { get; set; } = new List<RouteStop>();
    }

    public sealed class TransitRoute
    {
        public int Index { get; set; }
        public string DepartureTime { get; set; }
        public string ArrivalTime { get; set; }
        public string TotalTime { get; set; }
        public string TotalPrice { get; set; }
        public string TransferCount { get; set; }
        public string Distance { get; set; }
        public bool IsFast { get; set; }
        public bool IsCheap { get; set; }
        public bool IsEasy { get; set; }
        public List<RouteLeg> Legs { get; set; } = new List<RouteLeg>();

        public string TimeRange { get { return (DepartureTime ?? "") + "-" + (ArrivalTime ?? ""); } }
        public string PriceLabel { get { return string.IsNullOrEmpty(TotalPrice) ? "" : ("¥" + TotalPrice); } }
        public string TransferLabel { get { return "乗換" + (string.IsNullOrEmpty(TransferCount) ? "0" : TransferCount) + "回"; } }
        public string BadgesText
        {
            get
            {
                var list = new List<string>();
                if (IsFast) list.Add("早");
                if (IsEasy) list.Add("楽");
                if (IsCheap) list.Add("安");
                return string.Join(" ", list);
            }
        }
    }

    public sealed class ServiceStatusItem
    {
        public string LineName { get; set; }
        public string CompanyName { get; set; }
        public string Status { get; set; }
        public string Message { get; set; }
        public string UpdateText { get; set; }
        public bool IsTrouble { get; set; }
    }

    public sealed class ServiceStatusResponse
    {
        public string AreaName { get; set; }
        public string UpdateTimeText { get; set; }
        public List<ServiceStatusItem> Items { get; set; } = new List<ServiceStatusItem>();
    }

    public sealed class TimetableDirection
    {
        public string StationId { get; set; }
        public string StationName { get; set; }
        public string RailName { get; set; }
        public string Direction { get; set; }
        public string GroupId { get; set; }

        public string DisplayLabel
        {
            get { return (RailName ?? "") + " " + (Direction ?? "") + "方面"; }
        }
    }

    public sealed class TimetableDeparture
    {
        public string TimeText { get; set; }
        public string KindName { get; set; }
        public string KindColorHex { get; set; } = "#8CC63F";
        public string Destination { get; set; }
        public string TrainName { get; set; }
        public string TrackText { get; set; }
        public bool IsFirstStation { get; set; }
    }

    public sealed class TimetableHourGroup
    {
        public int Hour { get; set; }
        public List<TimetableDeparture> Departures { get; set; } = new List<TimetableDeparture>();
    }

    public sealed class TimetableResult
    {
        public string StationName { get; set; }
        public string RailName { get; set; }
        public string DirectionName { get; set; }
        public List<TimetableHourGroup> Hours { get; set; } = new List<TimetableHourGroup>();
    }

    public sealed class SavedSearch
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string From { get; set; }
        public string To { get; set; }
        public string Via { get; set; }
        public int TimeType { get; set; } = 1;
        public int SortOrder { get; set; } = 0;
        public long TimestampTicks { get; set; }
        public bool IsBookmark { get; set; }

        public string StarGlyph { get { return IsBookmark ? "★" : "☆"; } }
        public string StarColorHex { get { return IsBookmark ? "#FFD200" : "#777777"; } }

        public string DisplayRoute
        {
            get { return (From ?? "") + (string.IsNullOrWhiteSpace(Via) ? "" : " → " + Via) + " → " + (To ?? ""); }
        }

        public string DisplayMeta
        {
            get
            {
                var dt = new DateTimeOffset(TimestampTicks > 0 ? TimestampTicks : DateTimeOffset.Now.Ticks, TimeSpan.FromHours(9));
                string tt = TimeType == 4 ? "到着" : (TimeType == 3 ? "始発" : (TimeType == 2 ? "終電" : "出発"));
                string sr = SortOrder == 1 ? "乗換順" : (SortOrder == 2 ? "安い順" : "早い順");
                return dt.ToString("yyyy年MM月dd日(ddd) HH:mm") + " " + tt + " ・ " + sr;
            }
        }
    }

    public sealed class MapLineData
    {
        public string Name { get; set; }
        public string ColorHex { get; set; } = "#8CC63F";
        public bool IsLoop { get; set; }
        public List<StationSuggestion> Stations { get; set; } = new List<StationSuggestion>();
    }
}
