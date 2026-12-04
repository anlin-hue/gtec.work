using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Controllers
{
    [Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
    public class AdminController : Controller
    {
        private readonly IWebHostEnvironment _env;
        public AdminController(IWebHostEnvironment env) { _env = env; }

        // GET: /Admin
        public IActionResult Index()
        {
            return View();
        }

        // GET: /Admin/MdViewer?id={檔名}
        [HttpGet]
        public IActionResult MdViewer(string? id)
        {
            if (!string.IsNullOrWhiteSpace(id))
            {
                // 基本驗證：只允許字母、數字、底線、連字號
                foreach (var ch in id)
                {
                    if (!(char.IsLetterOrDigit(ch) || ch == '_' || ch == '-'))
                        return BadRequest("invalid id format"); // 更明確的錯誤訊息
                }

                ViewData["Id"] = id;   // 有傳 id，交給前端讀取對應 .md
            }
            else
            {
                ViewData["Id"] = "";   // 沒有 id，也正常顯示頁面
            }

            ViewBag.HeaderType = "Default"; // 指定頁首類型
            return View("MdViewer");  // 對應 Views/Admin/MdViewer.cshtml
        }

        // ---------- 修改 Action ----------
        /// <summary>
        /// 開啟指定的開發文件，使用獨立的 View
        /// </summary>
        /// <param name="id">文件 ID (通常對應檔名，不含副檔名)</param>
        /// <returns></returns>
        // GET: /Admin/ShowDocument?id={檔名}
        [HttpGet]
        public IActionResult ShowDocument(string? id)
        {
            if (!string.IsNullOrWhiteSpace(id))
            {
                // 基本驗證：只允許字母、數字、底線、連字號
                foreach (var ch in id)
                {
                    if (!(char.IsLetterOrDigit(ch) || ch == '_' || ch == '-'))
                        return BadRequest("invalid id format");
                }
                ViewData["Id"] = id;
            }
            else
            {
                ViewData["Id"] = "";
            }

            ViewBag.HeaderType = "Default"; // 指定頁首類型
            return View("ShowDocument"); // <--- 修改：回傳 ShowDocument.cshtml
        }
        // ---------- 修改 Action 結束 ----------

    }
}

