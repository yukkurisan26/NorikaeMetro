using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Windows.Data.Json;
using NorikaeMetro.Models;

namespace NorikaeMetro.Services
{
    public static class TransitService
    {
        private static readonly HttpClient Http = CreateClient();

        private static HttpClient CreateClient()
        {
            var c = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            c.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Mobile; rv:68.0) NorikaeMetro/1.0");
            return c;
        }

        private static async Task<JsonObject> FetchNextDataPropsAsync(string url)
        {
            string html = await Http.GetStringAsync(url);
            var m = Regex.Match(html, @"<script id=""__NEXT_DATA__""[^>]*>(.*?)</script>", RegexOptions.Singleline);
            if (!m.Success)
                throw new InvalidOperationException("検索データを取得できませんでした。");
            var root = JsonObject.Parse(m.Groups[1].Value);
            return GetObj(GetObj(root, "props"), "pageProps");
        }

        public static async Task<List<StationSuggestion>> SuggestStationsAsync(string query)
        {
            var list = new List<StationSuggestion>();
            if (string.IsNullOrWhiteSpace(query) || query.Trim().Length < 1) return list;
            try
            {
                string url = "https://express.heartrails.com/api/json?method=getStations&name=" + Uri.EscapeDataString(query.Trim());
                string json = await Http.GetStringAsync(url);
                var root = JsonObject.Parse(json);
                var resp = GetObj(root, "response");
                var arr = GetArr(resp, "station");
                if (arr == null) return list;
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var item in arr)
                {
                    if (item.ValueType != JsonValueType.Object) continue;
                    var o = item.GetObject();
                    string name = GetStr(o, "name");
                    if (string.IsNullOrEmpty(name)) continue;
                    string line = GetStr(o, "line");
                    string key = name + "|" + line;
                    if (!seen.Add(key)) continue;
                    list.Add(new StationSuggestion
                    {
                        Name = name,
                        Line = line,
                        Prefecture = GetStr(o, "prefecture"),
                        Longitude = GetNum(o, "x"),
                        Latitude = GetNum(o, "y")
                    });
                    if (list.Count >= 12) break;
                }
            }
            catch { }
            return list;
        }

        public static async Task<List<TransitRoute>> SearchRoutesAsync(RouteSearchQuery q)
        {
            var results = new List<TransitRoute>();
            if (q == null || string.IsNullOrWhiteSpace(q.From) || string.IsNullOrWhiteSpace(q.To))
                throw new ArgumentException("出発駅と到着駅を入力してください。");

            var dt = q.DateTime;
            int min = dt.Minute;
            int m1 = min / 10;
            int m2 = min % 10;
            string url = "https://transit.yahoo.co.jp/search/result"
                + "?from=" + Uri.EscapeDataString(q.From.Trim())
                + "&to=" + Uri.EscapeDataString(q.To.Trim())
                + (string.IsNullOrWhiteSpace(q.Via) ? "" : "&via=" + Uri.EscapeDataString(q.Via.Trim()))
                + "&y=" + dt.Year
                + "&m=" + dt.Month.ToString("00")
                + "&d=" + dt.Day.ToString("00")
                + "&hh=" + dt.Hour.ToString("00")
                + "&m1=" + m1
                + "&m2=" + m2
                + "&type=" + q.TimeType
                + "&s=" + q.SortOrder
                + "&ticket=ic&expkind=1&ws=3";

            var pp = await FetchNextDataPropsAsync(url);
            var nsp = GetObj(pp, "naviSearchParam");
            var features = GetArr(nsp, "featureInfoList");
            if (features == null || features.Count == 0)
                return results;

            int idx = 1;
            foreach (var fVal in features)
            {
                if (fVal.ValueType != JsonValueType.Object) continue;
                var f = fVal.GetObject();
                var sum = GetObj(f, "summaryInfo");
                var route = new TransitRoute
                {
                    Index = idx++,
                    DepartureTime = GetStr(sum, "departureTime"),
                    ArrivalTime = GetStr(sum, "arrivalTime"),
                    TotalTime = GetStr(sum, "totalTime"),
                    TotalPrice = GetStr(sum, "totalPrice"),
                    TransferCount = GetStr(sum, "transferCount"),
                    Distance = GetStr(sum, "distance"),
                    IsFast = GetBool(sum, "isFast"),
                    IsCheap = GetBool(sum, "isCheap"),
                    IsEasy = GetBool(sum, "isEasy")
                };

                var edges = GetArr(f, "edgeInfoList");
                if (edges != null)
                {
                    for (int i = 0; i < edges.Count; i++)
                    {
                        if (edges[i].ValueType != JsonValueType.Object) continue;
                        var e = edges[i].GetObject();
                        string timeText = "";
                        var ti = GetArr(e, "timeInfo");
                        if (ti != null && ti.Count > 0)
                        {
                            var parts = new List<string>();
                            foreach (var tv in ti)
                            {
                                if (tv.ValueType != JsonValueType.Object) continue;
                                string t = GetStr(tv.GetObject(), "time");
                                if (!string.IsNullOrEmpty(t)) parts.Add(t);
                            }
                            timeText = string.Join("\n", parts);
                        }

                        string platform = "";
                        var rp = GetObj(e, "ridingPositionInfo");
                        if (rp != null)
                        {
                            var depArr = GetArr(rp, "departure");
                            if (depArr != null && depArr.Count > 0)
                            {
                                string pNum = depArr[0].ValueType == JsonValueType.String ? depArr[0].GetString() : "";
                                string pUnit = depArr.Count > 1 && depArr[1].ValueType == JsonValueType.String ? depArr[1].GetString() : "番線";
                                if (!string.IsNullOrEmpty(pNum)) platform = pNum + pUnit + "発";
                            }
                        }

                        var priceObj = GetObj(e, "priceInfo");
                        string priceStr = GetStr(priceObj, "price");
                        string rail = GetStr(e, "railName") ?? "";
                        bool isWalk = rail.Contains("徒歩") || rail.Contains("歩く");

                        var leg = new RouteLeg
                        {
                            StationName = GetStr(e, "stationName") ?? GetStr(e, "pointName") ?? "",
                            StationCode = GetStr(e, "stationCode") ?? "",
                            TimeText = timeText,
                            RailName = rail,
                            Destination = GetStr(e, "destination") ?? "",
                            PlatformText = platform,
                            DurationText = GetStr(e, "timeOnBoard") ?? "",
                            PriceText = (!string.IsNullOrEmpty(priceStr) && priceStr != "0") ? ("¥" + priceStr) : "",
                            LineColorHex = PickLineColor(rail, isWalk),
                            IsFirst = i == 0,
                            IsLast = i == edges.Count - 1,
                            IsWalk = isWalk
                        };

                        var stops = GetArr(e, "stopStationList");
                        if (stops != null)
                        {
                            foreach (var sv in stops)
                            {
                                if (sv.ValueType != JsonValueType.Object) continue;
                                var so = sv.GetObject();
                                leg.Stops.Add(new RouteStop
                                {
                                    Name = GetStr(so, "name") ?? "",
                                    Time = GetStr(so, "departureTime") ?? ""
                                });
                            }
                        }
                        route.Legs.Add(leg);
                    }
                }
                results.Add(route);
            }
            return results;
        }

        public static async Task<ServiceStatusResponse> GetServiceStatusAsync(string areaId)
        {
            string id = string.IsNullOrEmpty(areaId) ? "4" : areaId;
            var pp = await FetchNextDataPropsAsync("https://transit.yahoo.co.jp/diainfo/area/" + id);
            var res = new ServiceStatusResponse
            {
                AreaName = GetStr(pp, "areaName") ?? "関東",
                UpdateTimeText = GetStr(pp, "updateTimeText") ?? ""
            };

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var troubles = GetArr(pp, "troubleRails");
            if (troubles != null)
            {
                foreach (var tv in troubles)
                {
                    if (tv.ValueType != JsonValueType.Object) continue;
                    var prop = GetObj(GetObj(tv.GetObject(), "routeInfo"), "property");
                    if (prop == null) continue;
                    string line = GetStr(prop, "displayName") ?? GetStr(prop, "railName") ?? "";
                    if (string.IsNullOrEmpty(line)) continue;
                    string msg = "";
                    string status = "運転状況";
                    string upd = "";
                    var diaArr = GetArr(prop, "diainfo");
                    if (diaArr != null && diaArr.Count > 0 && diaArr[0].ValueType == JsonValueType.Object)
                    {
                        var d0 = diaArr[0].GetObject();
                        status = GetStr(d0, "status") ?? "運転状況";
                        msg = GetStr(d0, "message") ?? "";
                        upd = GetStr(d0, "updateDate") ?? "";
                    }
                    seen.Add(line);
                    res.Items.Add(new ServiceStatusItem
                    {
                        LineName = line,
                        CompanyName = GetStr(prop, "companyName") ?? "",
                        Status = status,
                        Message = msg,
                        UpdateText = upd.Length >= 16 ? upd.Substring(5, 11).Replace("-", "/") + "更新" : res.UpdateTimeText,
                        IsTrouble = true
                    });
                }
            }

            var trains = GetArr(pp, "diainfoTrainFeatures");
            if (trains != null)
            {
                foreach (var outer in trains)
                {
                    if (outer.ValueType == JsonValueType.Array)
                    {
                        foreach (var inner in outer.GetArray())
                            TryAddNormalRail(inner, res.Items, seen, res.UpdateTimeText);
                    }
                    else if (outer.ValueType == JsonValueType.Object)
                    {
                        TryAddNormalRail(outer, res.Items, seen, res.UpdateTimeText);
                    }
                }
            }
            return res;
        }

        private static void TryAddNormalRail(IJsonValue val, List<ServiceStatusItem> list, HashSet<string> seen, string fallbackTime)
        {
            if (val.ValueType != JsonValueType.Object) return;
            var prop = GetObj(GetObj(val.GetObject(), "routeInfo"), "property");
            if (prop == null) return;
            string line = GetStr(prop, "displayName") ?? GetStr(prop, "railName") ?? "";
            if (string.IsNullOrEmpty(line) || !seen.Add(line)) return;
            list.Add(new ServiceStatusItem
            {
                LineName = line,
                CompanyName = GetStr(prop, "companyName") ?? "",
                Status = "平常運転",
                Message = "現在、遅延・運休などの情報はありません。",
                UpdateText = fallbackTime,
                IsTrouble = false
            });
        }

        public static async Task<List<StationSuggestion>> SearchTimetableStationsAsync(string query)
        {
            var list = new List<StationSuggestion>();
            if (string.IsNullOrWhiteSpace(query)) return list;
            var pp = await FetchNextDataPropsAsync("https://transit.yahoo.co.jp/station/time/search?q=" + Uri.EscapeDataString(query.Trim()));
            var features = GetArr(pp, "stationFeatures");
            if (features == null) return list;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var fv in features)
            {
                if (fv.ValueType != JsonValueType.Object) continue;
                var o = fv.GetObject();
                var stations = GetArr(o, "Station");
                if (stations != null && stations.Count > 0)
                {
                    foreach (var sv in stations)
                    {
                        if (sv.ValueType != JsonValueType.Object) continue;
                        var so = sv.GetObject();
                        string id = GetStr(so, "Id");
                        string name = GetStr(so, "Name");
                        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(name) || !seen.Add(id)) continue;
                        list.Add(new StationSuggestion
                        {
                            StationCode = id,
                            Name = name,
                            Line = GetStr(so, "Railway") ?? ""
                        });
                        if (list.Count >= 16) return list;
                    }
                }
            }
            return list;
        }

        public static async Task<List<TimetableDirection>> GetStationDirectionsAsync(string stationId)
        {
            var list = new List<TimetableDirection>();
            if (string.IsNullOrEmpty(stationId)) return list;
            var pp = await FetchNextDataPropsAsync("https://transit.yahoo.co.jp/timetable/" + Uri.EscapeDataString(stationId));
            var dd = GetObj(pp, "directionDetail");
            string stationName = GetStr(dd, "stationName") ?? "";
            var routes = GetArr(GetObj(dd, "directionItem"), "routeInfos");
            if (routes == null) return list;
            foreach (var rv in routes)
            {
                if (rv.ValueType != JsonValueType.Object) continue;
                var ro = rv.GetObject();
                string rail = GetStr(ro, "railName") ?? "";
                var groups = GetArr(ro, "railGroup");
                if (groups == null) continue;
                foreach (var gv in groups)
                {
                    if (gv.ValueType != JsonValueType.Object) continue;
                    var go = gv.GetObject();
                    string gid = GetStr(go, "groupId");
                    if (string.IsNullOrEmpty(gid)) continue;
                    list.Add(new TimetableDirection
                    {
                        StationId = stationId,
                        StationName = stationName,
                        RailName = rail,
                        Direction = GetStr(go, "direction") ?? "",
                        GroupId = gid
                    });
                }
            }
            return list;
        }

        public static async Task<TimetableResult> GetTimetableAsync(string stationId, string groupId, int dayKind)
        {
            string url = "https://transit.yahoo.co.jp/timetable/" + Uri.EscapeDataString(stationId) + "/" + Uri.EscapeDataString(groupId) + "?kind=" + dayKind;
            var pp = await FetchNextDataPropsAsync(url);
            var ti = GetObj(pp, "timetableItem");
            var result = new TimetableResult
            {
                StationName = GetStr(ti, "stationName") ?? "",
                RailName = GetStr(ti, "railName") ?? "",
                DirectionName = GetStr(ti, "directionName") ?? ""
            };

            var kindNames = new Dictionary<string, string>(StringComparer.Ordinal);
            var kindColors = new Dictionary<string, string>(StringComparer.Ordinal);
            var destNames = new Dictionary<string, string>(StringComparer.Ordinal);
            var master = GetObj(ti, "master");
            var kinds = GetArr(master, "kind");
            if (kinds != null)
            {
                foreach (var kv in kinds)
                {
                    if (kv.ValueType != JsonValueType.Object) continue;
                    var ko = kv.GetObject();
                    string id = GetStr(ko, "id") ?? "";
                    kindNames[id] = GetStr(ko, "name") ?? "";
                    kindColors[id] = ConvertRgbDecimalToHex(GetStr(ko, "color"));
                }
            }
            var dests = GetArr(master, "destination");
            if (dests != null)
            {
                foreach (var dv in dests)
                {
                    if (dv.ValueType != JsonValueType.Object) continue;
                    var doObj = dv.GetObject();
                    destNames[GetStr(doObj, "id") ?? ""] = GetStr(doObj, "name") ?? "";
                }
            }

            var hours = GetArr(ti, "hourTimeTable");
            if (hours != null)
            {
                foreach (var hv in hours)
                {
                    if (hv.ValueType != JsonValueType.Object) continue;
                    var ho = hv.GetObject();
                    int hourVal;
                    if (!int.TryParse(GetStr(ho, "hour"), out hourVal)) continue;
                    var group = new TimetableHourGroup { Hour = hourVal };
                    var mins = GetArr(ho, "minTimeTable");
                    if (mins != null)
                    {
                        foreach (var mv in mins)
                        {
                            if (mv.ValueType != JsonValueType.Object) continue;
                            var mo = mv.GetObject();
                            string minStr = GetStr(mo, "minute") ?? "0";
                            int mVal;
                            int.TryParse(minStr, out mVal);
                            string kid = GetStr(mo, "kindId") ?? "";
                            string did = GetStr(mo, "destinationId") ?? "";
                            string kName;
                            kindNames.TryGetValue(kid, out kName);
                            string kCol;
                            if (!kindColors.TryGetValue(kid, out kCol) || string.IsNullOrEmpty(kCol)) kCol = "#8CC63F";
                            string dName;
                            destNames.TryGetValue(did, out dName);
                            string track = GetStr(mo, "trackNumber") ?? "";
                            group.Departures.Add(new TimetableDeparture
                            {
                                TimeText = hourVal.ToString("00") + ":" + mVal.ToString("00"),
                                KindName = string.IsNullOrEmpty(kName) ? "普通" : kName,
                                KindColorHex = kCol,
                                Destination = string.IsNullOrEmpty(dName) ? "" : (dName + "行き"),
                                TrainName = GetStr(mo, "trainName") ?? "",
                                TrackText = string.IsNullOrEmpty(track) ? "" : (track + "番線"),
                                IsFirstStation = GetStr(mo, "firstStation") == "true"
                            });
                        }
                    }
                    result.Hours.Add(group);
                }
            }
            return result;
        }

        public static async Task<List<string>> GetPrefecturesAsync(string area)
        {
            var list = new List<string>();
            string url = "https://express.heartrails.com/api/json?method=getPrefectures"
                + (string.IsNullOrEmpty(area) ? "" : "&area=" + Uri.EscapeDataString(area));
            string json = await Http.GetStringAsync(url);
            var arr = GetArr(GetObj(JsonObject.Parse(json), "response"), "prefecture");
            if (arr != null)
                foreach (var v in arr)
                    if (v.ValueType == JsonValueType.String) list.Add(v.GetString());
            return list;
        }

        public static async Task<List<string>> GetLinesByPrefectureAsync(string prefecture)
        {
            var list = new List<string>();
            string url = "https://express.heartrails.com/api/json?method=getLines&prefecture=" + Uri.EscapeDataString(prefecture);
            string json = await Http.GetStringAsync(url);
            var arr = GetArr(GetObj(JsonObject.Parse(json), "response"), "line");
            if (arr != null)
                foreach (var v in arr)
                    if (v.ValueType == JsonValueType.String) list.Add(v.GetString());
            return list;
        }

        public static async Task<MapLineData> GetLineStationsAsync(string lineName)
        {
            string url = "https://express.heartrails.com/api/json?method=getStations&line=" + Uri.EscapeDataString(lineName);
            string json = await Http.GetStringAsync(url);
            var arr = GetArr(GetObj(JsonObject.Parse(json), "response"), "station");
            var data = new MapLineData
            {
                Name = lineName,
                ColorHex = PickLineColor(lineName, false),
                IsLoop = lineName.Contains("山手") || lineName.Contains("大阪環状") || lineName.Contains("大江戸")
            };
            if (arr != null)
            {
                foreach (var v in arr)
                {
                    if (v.ValueType != JsonValueType.Object) continue;
                    var o = v.GetObject();
                    data.Stations.Add(new StationSuggestion
                    {
                        Name = GetStr(o, "name") ?? "",
                        Line = lineName,
                        Prefecture = GetStr(o, "prefecture") ?? "",
                        Longitude = GetNum(o, "x"),
                        Latitude = GetNum(o, "y")
                    });
                }
            }
            return data;
        }

        public static string PickLineColor(string railName, bool isWalk)
        {
            if (isWalk) return "#777777";
            string r = railName ?? "";
            if (r.Contains("山手")) return "#9ACD32";
            if (r.Contains("中央")) return "#F15A22";
            if (r.Contains("京浜東北") || r.Contains("東西")) return "#00B2E5";
            if (r.Contains("総武")) return "#FFD400";
            if (r.Contains("銀座")) return "#FF9500";
            if (r.Contains("丸ノ内") || r.Contains("京葉")) return "#E60012";
            if (r.Contains("日比谷")) return "#B5B5AC";
            if (r.Contains("千代田")) return "#00BB85";
            if (r.Contains("有楽町")) return "#C1A470";
            if (r.Contains("半蔵門")) return "#8F76D6";
            if (r.Contains("南北")) return "#00AC9B";
            if (r.Contains("副都心")) return "#9C5E31";
            if (r.Contains("大江戸")) return "#B6007A";
            if (r.Contains("東海道")) return "#F68B1E";
            if (r.Contains("新幹線")) return "#0072BC";
            if (r.Contains("東武") || r.Contains("小田急")) return "#0068B7";
            if (r.Contains("京王")) return "#DD0077";
            if (r.Contains("東急")) return "#DA0442";
            if (r.Contains("京急")) return "#00A7DB";
            if (r.Contains("バス")) return "#6699AA";
            return "#8CC63F";
        }

        private static string ConvertRgbDecimalToHex(string dec)
        {
            if (string.IsNullOrEmpty(dec) || dec.Length < 1) return "#8CC63F";
            string padded = dec.PadLeft(9, '0');
            if (padded.Length != 9) return "#8CC63F";
            int r, g, b;
            if (int.TryParse(padded.Substring(0, 3), out r) &&
                int.TryParse(padded.Substring(3, 3), out g) &&
                int.TryParse(padded.Substring(6, 3), out b))
            {
                if (r < 50 && g < 50 && b < 50) return "#CCCCCC";
                return "#" + r.ToString("X2") + g.ToString("X2") + b.ToString("X2");
            }
            return "#8CC63F";
        }

        private static JsonObject GetObj(JsonObject o, string key)
        {
            if (o == null || !o.ContainsKey(key) || o[key].ValueType != JsonValueType.Object) return null;
            return o[key].GetObject();
        }

        private static JsonArray GetArr(JsonObject o, string key)
        {
            if (o == null || !o.ContainsKey(key) || o[key].ValueType != JsonValueType.Array) return null;
            return o[key].GetArray();
        }

        private static string GetStr(JsonObject o, string key)
        {
            if (o == null || !o.ContainsKey(key)) return null;
            var v = o[key];
            if (v.ValueType == JsonValueType.String) return v.GetString();
            if (v.ValueType == JsonValueType.Number) return v.GetNumber().ToString();
            if (v.ValueType == JsonValueType.Boolean) return v.GetBoolean() ? "true" : "false";
            return null;
        }

        private static bool GetBool(JsonObject o, string key)
        {
            if (o == null || !o.ContainsKey(key)) return false;
            var v = o[key];
            return v.ValueType == JsonValueType.Boolean && v.GetBoolean();
        }

        private static double GetNum(JsonObject o, string key)
        {
            if (o == null || !o.ContainsKey(key)) return 0;
            var v = o[key];
            if (v.ValueType == JsonValueType.Number) return v.GetNumber();
            double d;
            if (v.ValueType == JsonValueType.String && double.TryParse(v.GetString(), out d)) return d;
            return 0;
        }
    }
}
