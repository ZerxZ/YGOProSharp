using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace YGOProSharp.Core
{
    public static class BanlistManager
    {
        private static readonly object s_gate = new();
        private static volatile List<Banlist> s_banlists = new();

        public static List<Banlist> Banlists
        {
            get => s_banlists;
            private set => s_banlists = value;
        }

        public static void Init(string fileName)
        {
            List<Banlist> parsed = ParseText(File.ReadAllText(fileName));
            lock (s_gate)
                s_banlists = parsed;
        }

        /// <summary>
        /// 按顺序加载多个禁限表文件（例如 DIY / expansions / 基础 <c>lflist.conf</c>），跳过不存在的可选路径。
        /// </summary>
        public static void Init(IEnumerable<string> fileNames)
        {
            ArgumentNullException.ThrowIfNull(fileNames);

            List<Banlist> loaded = new();
            foreach (string fileName in fileNames)
            {
                if (string.IsNullOrWhiteSpace(fileName) || !File.Exists(fileName))
                    continue;

                loaded.AddRange(ParseText(File.ReadAllText(fileName)));
            }

            lock (s_gate)
                s_banlists = loaded;
        }

        /// <summary>兼容原有静态读取接口。各宿主自行持有本次加载结果，不反向查询全局列表。</summary>
        public static void Publish(IEnumerable<Banlist> banlists)
        {
            ArgumentNullException.ThrowIfNull(banlists);
            var snapshot = banlists.ToList();
            lock (s_gate)
                s_banlists = snapshot;
        }

        /// <summary>
        /// 追加或前置加载额外的禁限表文件（默认前置，使扩展/DIY 禁限表排在前面，与主流 srvpro 习惯一致）。
        /// </summary>
        public static int LoadAdditional(string fileName, bool prepend = true)
        {
            if (string.IsNullOrWhiteSpace(fileName) || !File.Exists(fileName))
                return 0;

            List<Banlist> parsed = ParseText(File.ReadAllText(fileName));
            if (parsed.Count == 0)
                return 0;

            lock (s_gate)
            {
                List<Banlist> next = new(s_banlists.Count + parsed.Count);
                if (prepend)
                {
                    next.AddRange(parsed);
                    next.AddRange(s_banlists);
                }
                else
                {
                    next.AddRange(s_banlists);
                    next.AddRange(parsed);
                }

                s_banlists = next;
            }

            return parsed.Count;
        }

        public static void AddBanlist(Banlist banlist, bool prepend = false)
        {
            ArgumentNullException.ThrowIfNull(banlist);
            lock (s_gate)
            {
                List<Banlist> next = new(s_banlists.Count + 1);
                if (prepend)
                {
                    next.Add(banlist);
                    next.AddRange(s_banlists);
                }
                else
                {
                    next.AddRange(s_banlists);
                    next.Add(banlist);
                }

                s_banlists = next;
            }
        }

        public static Banlist? TryGetAt(int index)
        {
            List<Banlist> snapshot = s_banlists;
            return (uint)index < (uint)snapshot.Count ? snapshot[index] : null;
        }

        public static List<Banlist> ParseText(string text)
        {
            List<Banlist> banlists = new List<Banlist>();
            Banlist? current = null;
            using StringReader reader = new(text);

            while (reader.ReadLine() is { } rawLine)
            {
                string line = rawLine.Trim();
                if (line.Length == 0)
                    continue;
                if (line.StartsWith("#"))
                    continue;
                if (line.StartsWith("!"))
                {
                    current = new Banlist(line[1..].Trim());
                    banlists.Add(current);
                    continue;
                }
                if (line.StartsWith("$"))
                {
                    if (current != null && line.Equals("$whitelist", StringComparison.OrdinalIgnoreCase))
                        current.EnableWhitelistMode();
                    continue;
                }
                if (current == null)
                    continue;
                string[] data = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (data.Length < 2)
                    continue;
                if (!int.TryParse(data[0], out int id) || !int.TryParse(data[1], out int count))
                    continue;
                current.Add(id, count);
            }

            return banlists;
        }

        public static int GetIndex(uint hash)
        {
            List<Banlist> snapshot = s_banlists;
            for (int i = 0; i < snapshot.Count; i++)
                if (snapshot[i].Hash == hash)
                    return i;
            return 0;
        }

        public static bool TryGetIndex(uint hash, out int index)
        {
            List<Banlist> snapshot = s_banlists;
            for (int i = 0; i < snapshot.Count; i++)
            {
                if (snapshot[i].Hash == hash)
                {
                    index = i;
                    return true;
                }
            }

            index = -1;
            return false;
        }

        public static Banlist? FindByName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return null;

            string trimmed = name.Trim();
            List<Banlist> snapshot = s_banlists;
            return snapshot.FirstOrDefault(b => string.Equals(b.Name, trimmed, StringComparison.OrdinalIgnoreCase));
        }

        public static bool TryGetByHash(uint hash, out Banlist? banlist)
        {
            List<Banlist> snapshot = s_banlists;
            for (int i = 0; i < snapshot.Count; i++)
            {
                if (snapshot[i].Hash == hash)
                {
                    banlist = snapshot[i];
                    return true;
                }
            }

            banlist = null;
            return false;
        }
    }
}
