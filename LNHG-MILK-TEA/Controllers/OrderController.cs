using System;
using System.Data.Entity;
using System.Data.SqlClient;
using System.Linq;
using System.Web.Mvc;
using LNHG_MILK_TEA.Models;

namespace LNHG_MILK_TEA.Controllers
{
    public class OrderController : Controller
    {
        private MilkTeaContext db = new MilkTeaContext();

        // Kiểm tra quyền Admin
        private bool IsAdmin()
        {
            return Session["UserID"] != null
                && Convert.ToString(Session["Role"]) == "Admin";
        }

        // Danh sách đơn hàng
        public ActionResult Index()
        {
            if (Session["UserID"] == null)
                return RedirectToAction("Login", "Account");

            if (!IsAdmin())
                return new HttpStatusCodeResult(403);

            var orders = db.Orders
                .Include(o => o.Customer)
                .Include(o => o.Payments)
                .OrderByDescending(o => o.OrderDate)
                .ToList();

            return View(orders);
        }

        // Chi tiết đơn hàng
        public ActionResult Details(int id)
        {
            if (Session["UserID"] == null)
                return RedirectToAction("Login", "Account");

            if (!IsAdmin())
                return new HttpStatusCodeResult(403);

            var order = db.Orders
                .Include(o => o.Customer)
                .Include(o => o.OrderDetails.Select(d => d.Product))
                .Include(o => o.Payments)
                .FirstOrDefault(o => o.OrderID == id);

            if (order == null)
                return HttpNotFound();

            return View(order);
        }

        // Cập nhật trạng thái đơn hàng bằng Stored Procedure
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult UpdateStatus(int id, string status)
        {
            if (Session["UserID"] == null)
                return RedirectToAction("Login", "Account");

            if (!IsAdmin())
                return new HttpStatusCodeResult(403);

            string[] validStatuses =
            {
                "Chờ xác nhận",
                "Đang giao hàng",
                "Đã giao hàng",
                "Đã hủy"
            };

            if (string.IsNullOrWhiteSpace(status)
                || !validStatuses.Contains(status))
            {
                TempData["Error"] = "Trạng thái đơn hàng không hợp lệ.";
                return RedirectToAction("Details", new { id = id });
            }

            var order = db.Orders.Find(id);

            if (order == null)
                return HttpNotFound();

            // Không gọi thủ tục nếu trạng thái không thay đổi
            if (order.Status == status)
            {
                TempData["Message"] = "Đơn hàng đang ở trạng thái này.";
                return RedirectToAction("Details", new { id = id });
            }

            try
            {
                SqlParameter orderIdParameter =
                    new SqlParameter("@OrderID", id);

                // Xác nhận đơn và tự động trừ tồn kho
                if (status == "Đang giao hàng")
                {
                    db.Database.ExecuteSqlCommand(
                        "EXEC dbo.sp_ConfirmOrder @OrderID",
                        orderIdParameter
                    );
                }
                // Hủy đơn và hoàn kho nếu trước đó đã trừ kho
                else if (status == "Đã hủy")
                {
                    db.Database.ExecuteSqlCommand(
                        "EXEC dbo.sp_CancelOrder @OrderID",
                        orderIdParameter
                    );
                }
                // Cập nhật các trạng thái còn lại
                else
                {
                    SqlParameter newStatusParameter =
                        new SqlParameter("@NewStatus", status);

                    db.Database.ExecuteSqlCommand(
                        "EXEC dbo.sp_UpdateOrderStatus @OrderID, @NewStatus",
                        orderIdParameter,
                        newStatusParameter
                    );
                }

                TempData["Message"] =
                    "Cập nhật trạng thái đơn hàng thành công!";
            }
            catch (Exception ex)
            {
                TempData["Error"] =
                    "Không thể cập nhật đơn hàng: " + ex.Message;
            }

            return RedirectToAction("Details", new { id = id });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                db.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}