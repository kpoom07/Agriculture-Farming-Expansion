#nullable enable
using System;
using AgricultureExpansion.Utilities;

namespace AgricultureExpansion.Integration
{
    public sealed class GameEconomyAdapter : IFarmEconomyAdapter
    {
        public bool IsAvailable => SaveGameManager.Current != null;

        public float GetPlayerMoney() => SaveGameManager.Current?.Money ?? 0f;

        public bool TrySpendMoney(float amount, string transactionKey, int gameDay, bool showNotification = true)
        {
            if (amount <= 0f)
                return true;

            if (SaveGameManager.Current == null || SaveGameManager.Current.Money < amount)
                return false;

            try
            {
                var info = new TransactionInfo(transactionKey, isTaxDeductible: true);
                return GameManager.ChangeMoneySafe(
                    -amount,
                    info,
                    gameDay > 0 ? gameDay : TimeHelper.CurrentDay,
                    address: null,
                    force: false,
                    showNotification: showNotification);
            }
            catch (Exception ex)
            {
                ModLogger.Error($"GameManager.ChangeMoneySafe failed ({transactionKey})", ex);
                return false;
            }
        }
    }
}
