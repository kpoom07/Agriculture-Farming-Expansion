#nullable enable
using System.Collections.Generic;
using System.Linq;
using Dialogs;
using Entities;
using Helpers;
using Localizor;
using Streets;
using UI.Dialog;
using UI.Notification;

namespace AgricultureExpansion.Integration
{
    /// <summary>
    /// Native Phone Contact Dialog for "AgriFarm Supply Co." so players order physical farm racks,
    /// orchard planters, livestock pens, troughs, and processing machines via delivery contracts.
    /// </summary>
    public sealed class FarmSupplierDialog : Dialog
    {
        public FarmSupplierDialog()
        {
            npcNameKey = GameEquipmentRegistrar.SupplierContactId;
            DialogController.current.ShowEntry(Start());
        }

        private DialogEntry Start()
        {
            var contactAddress = DialogController.current.contact.Address ?? GameEquipmentRegistrar.SupplierAddress;

            bool hasAddress = SaveGameManager.Current?.BuildingRegistrations != null &&
                              SaveGameManager.Current.BuildingRegistrations.Any(x => x != null && x.RentedByPlayer);

            bool hasPending = SaveGameManager.Current?.FurnitureDeliveryContracts != null &&
                              SaveGameManager.Current.FurnitureDeliveryContracts.Any(x => x != null && x.fromAddress == contactAddress);

            if (!hasAddress)
                return NoAddresses();

            if (hasPending)
                return AlreadyHasPendingDelivery(false);

            return new DialogEntry
            {
                messageData = "agrifarm.supplier.dialog_start".Localize(),
                Template = DialogEntry.TemplateType.Text,
                headerKey = npcNameKey,
                OnVisible = () => DialogController.current.ShowEntry(FurnitureDeliveryContract())
            };
        }

        private DialogEntry FurnitureDeliveryContract()
        {
            return new DialogEntry
            {
                messageData = "agrifarm.supplier.dialog_order_prompt".Localize(),
                headerKey = "dialog_furniture_delivery_header",
                Template = DialogEntry.TemplateType.Input,
                ConfirmTextOverride = "furniture_delivery_dialog_order".Localize(),
                InputTemplate = DialogEntry.InputTemplateName.FurnitureDeliverySettings,
                OnConfirm = OnDeliveryContractSettingsSet,
                OnCancel = DialogController.current.CancelDialog,
                onCancelMessage = new TextMessage("ba:messagetype_contacts_message_player_cancel_call")
            };
        }

        private static DialogEntry NoAddresses()
        {
            DialogController.current.contact.SendMessage(
                new TextMessage("agrifarm.supplier.dialog_no_address", null, true, true));

            return new DialogEntry
            {
                messageData = "agrifarm.supplier.dialog_no_address".Localize(),
                Template = DialogEntry.TemplateType.Text,
                OnVisible = DialogController.current.dialogType == DialogType.PhoneCall
                    ? DialogController.current.FinishDialog
                    : null,
                OnCancel = DialogController.current.dialogType == DialogType.Physical
                    ? DialogController.current.FinishDialog
                    : null
            };
        }

        private DialogEntry AlreadyHasPendingDelivery(bool continueConversation)
        {
            return new DialogEntry
            {
                messageData = (continueConversation
                    ? "agrifarm.supplier.dialog_anything_else"
                    : "agrifarm.supplier.dialog_existing_delivery").Localize(),
                headerKey = npcNameKey,
                OnCancel = DialogController.current.FinishDialog,
                OnConfirm = FurnitureDeliveryContract,
                ConfirmTextOverride = "furniture_delivery_dialog_order".Localize(),
                OnSecondOption = OnShowFurnitureDeliveriesList,
                SecondOptionTextOverride = "dialog_furniture_deliveries_manage_deliveries"
            };
        }

        private static DialogEntry OnShowFurnitureDeliveriesList()
        {
            return new DialogEntry
            {
                OnCancel = DialogController.current.CancelDialog,
                Template = DialogEntry.TemplateType.Input,
                InputTemplate = DialogEntry.InputTemplateName.FurnitureDeliveriesList
            };
        }

        private DialogEntry? OnDeliveryContractSettingsSet()
        {
            var settings = DialogController.current.GetInputComponent<FurnitureDeliveryContractSettings>();
            if (settings == null)
                return null;

            if (settings.selectedAddress == null)
            {
                Notifications.ShowError("common_notification_select_address", "common_notification_select_address");
                return null;
            }

            if (settings.selectedDeliverySlot == (-1, -1))
            {
                Notifications.ShowError("common_notification_select_delivery_time", "common_notification_select_delivery_time");
                return null;
            }

            if (settings.TotalItemsToDeliverAmount <= 0)
            {
                Notifications.ShowError("dialog_furniture_delivery_select_items_notification", "dialog_furniture_delivery_select_items_notification");
                return null;
            }

            var itemsToDeliver = settings.itemsToDeliver
                .Select(item => new FurnitureDeliveryItem
                {
                    itemName = item.itemName,
                    amount = item.amount,
                    pricePerUnit = item.price
                })
                .ToList();

            var contract = new FurnitureDeliveryContract
            {
                fromAddress = DialogController.current.contact.Address ?? GameEquipmentRegistrar.SupplierAddress,
                toAddress = settings.selectedAddress,
                dayOfDelivery = settings.selectedDeliverySlot.Item1,
                hourOfDelivery = settings.selectedDeliverySlot.Item2,
                itemsToDeliver = itemsToDeliver,
                deliveryFee = FurnitureDeliveryContractSettings.deliveryFee
            };

            SaveGameManager.Current.FurnitureDeliveryContracts.Add(contract);

            var reg = BuildingHelper.GetBuildingRegistration(settings.selectedAddress);
            var businessName = reg?.BusinessName ?? string.Empty;
            var itemsText = string.Join("<br>", itemsToDeliver.Select(i => $"{i.amount}x {i.itemName.GetLocalization()}"));

            var messageData = new Dictionary<string, string>
            {
                { "amount", settings.TotalItemsToDeliverAmount.ToString() },
                { "address", settings.selectedAddress.ToFormattedString() },
                { "text", itemsText },
                { "day", contract.dayOfDelivery.ToString() },
                { "hour", contract.hourOfDelivery.GetFormattedTime() },
                { "businessName", businessName }
            };

            DialogController.current.contact.ReceivePlayerMessage(
                new TextMessage("agrifarm.supplier.dialog_order_prompt", messageData, true));

            DialogController.current.contact.SendMessage(
                new TextMessage("agrifarm.supplier.dialog_confirmed", null, true));

            return new DialogEntry
            {
                messageData = "agrifarm.supplier.dialog_confirmed".Localize(),
                InputTemplate = DialogEntry.InputTemplateName.None,
                OnVisible = () => AlreadyHasPendingDelivery(true).ShowEntry()
            };
        }
    }
}
