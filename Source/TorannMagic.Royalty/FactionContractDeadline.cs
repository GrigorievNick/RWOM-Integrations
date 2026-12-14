using RimWorld;
using RimWorld.QuestGen;

namespace TorannMagic.Royalty;

internal static class FactionContractDeadline
{
    internal static void AddDeadline(this Quest quest, int ticks)
    {
        // Choosing a reward removes other QuestParts and changes subsequent part indices.
        const string expired = "TM_Royalty_ContractExpired";
        quest.Delay(ticks, null, outSignalComplete: expired, isQuestTimeout: true);
        quest.End(QuestEndOutcome.Fail, inSignal: expired, sendStandardLetter: true);
    }
}
