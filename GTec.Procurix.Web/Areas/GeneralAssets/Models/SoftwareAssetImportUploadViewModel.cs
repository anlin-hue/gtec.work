using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace GTec.Procurix.Web.Areas.GeneralAssets.Models
{
    public class SoftwareAssetImportUploadViewModel
    {
        [Required(ErrorMessage = "請選擇匯入檔案。")]
        [Display(Name = "匯入檔案")]
        public IFormFile? File { get; set; }
    }
}
