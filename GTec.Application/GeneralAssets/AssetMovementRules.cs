namespace GTec.Application.GeneralAssets
{
    public static class AssetMovementRules
    {
        public static bool IsAllowed(string? movementTypeCode, string? currentStatusCode)
        {
            if (string.IsNullOrWhiteSpace(movementTypeCode) || string.IsNullOrWhiteSpace(currentStatusCode))
            {
                return false;
            }

            var movementCode = movementTypeCode.Trim().ToUpperInvariant();
            var statusCode = currentStatusCode.Trim().ToUpperInvariant();

            return movementCode switch
            {
                AssetMovementCodes.Issue => statusCode == AssetStatusCodes.Spare,
                AssetMovementCodes.Return => statusCode == AssetStatusCodes.InUse,
                AssetMovementCodes.EmployeeTransfer => statusCode == AssetStatusCodes.InUse,
                AssetMovementCodes.DepartmentTransfer => statusCode != AssetStatusCodes.Disposed,
                AssetMovementCodes.LocationTransfer => statusCode != AssetStatusCodes.Disposed,
                AssetMovementCodes.SendRepair => statusCode is AssetStatusCodes.InUse or AssetStatusCodes.Spare,
                AssetMovementCodes.RepairComplete => statusCode == AssetStatusCodes.Repair,
                AssetMovementCodes.Retire => statusCode is AssetStatusCodes.InUse or AssetStatusCodes.Spare or AssetStatusCodes.Repair,
                AssetMovementCodes.Dispose => statusCode == AssetStatusCodes.Retired,
                _ => false
            };
        }
    }
}
