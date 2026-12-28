using System.Linq;
using System.Web.Mvc;
using LNHG_MILK_TEA.Models;

namespace LNHG_MILK_TEA.Controllers
{
    public class ProductController : Controller
    {
        private MilkTeaContext db = new MilkTeaContext();

        public ActionResult Index()
        {
            return View(db.Products.ToList());
        }

        public ActionResult Details(int id)
        {
            var product = db.Products.Find(id);
            if (product == null) return HttpNotFound();
            return View(product);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }
}