using GTec.Application.Inventory;
using Microsoft.Extensions.Localization;
namespace GTec.Procurix.Web.Inventory;
public sealed class InventoryStorageMessages(IStringLocalizer<InventoryResource> text) : IInventoryStorageMessages
{
    public string Format(string code, params object[] arguments) => text["Capture.Validation."+code,arguments].Value;
}
