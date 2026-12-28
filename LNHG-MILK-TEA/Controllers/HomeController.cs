using System;
using System.Web.Mvc;
using LNHG_MILK_TEA.Models;

namespace LNHG_MILK_TEA.Controllers
{
    public class HomeController : Controller
    {
        public ActionResult Index()
        {
            try
            {
                using (var db = new MilkTeaContext())
                {
                    db.Database.Connection.Open();

                    ViewBag.DatabaseStatus =
                        "Kết nối SQL Server thành công!";

                    db.Database.Connection.Close();
                }
            }
            catch (Exception ex)
            {
                ViewBag.DatabaseStatus =
                    "Kết nối thất bại: " + ex.Message;
            }

            return View();
        }

        public ActionResult About()
        {
            ViewBag.Message = "Your application description page.";
            return View();
        }

        public ActionResult Contact()
        {
            ViewBag.Message = "Your contact page.";
            return View();
        }
    }
}