using System.Collections.Generic;

namespace TorannMagic.Achievements
{
    public static class MilestoneTransitions
    {
        public static IEnumerable<string> Compare(IReadOnlyDictionary<string,int> before,
            IReadOnlyDictionary<string,int> after, IReadOnlyDictionary<string,int> domains, bool success)
        {
            if (!success) yield break;
            var results = new HashSet<string>();
            foreach (var path in after)
            {
                before.TryGetValue(path.Key, out int old);
                string milestone = old == 0 && path.Value == 1 ? "dedication"
                    : old == 2 && path.Value == 3 ? "mastery"
                    : old == 3 && path.Value == 4 ? "ascension" : null;
                if (milestone == null) continue;
                if (results.Add(milestone)) yield return milestone;
                if (milestone == "mastery" && domains.TryGetValue(path.Key, out int domain) && domain == 3 && results.Add("hybrid"))
                    yield return "hybrid";
            }
        }
    }
}
