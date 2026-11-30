using System;

// One defect code tuple attached to furniture: maintenance (room) code, location code and material code. Field
// names are serialized in FurnitureCatalog.asset and must not change.
[Serializable]
public class FurnitureDefectCatalogEntry
{
    public string mntnCd;
    public string locCd;
    public string mtrlCd;
}
