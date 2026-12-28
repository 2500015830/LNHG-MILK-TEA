using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Mvc;
using System.Data.Entity;
using LNHG_MILK_TEA.Models;

namespace LNHG_MILK_TEA.Controllers
{
    public class CartController : Controller
    {
        private MilkTeaContext db = new MilkTeaContext();

        // Hiển thị giỏ hàng
        public ActionResult Index()
        {
            var cart = Session["Cart"] as List<CartItem>;

            if (cart == null)
            {
                cart = new List<CartItem>();
            }

            return View(cart);
        }

        // Thêm sản phẩm vào giỏ hàng
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult AddToCart(int id, int quantity = 1,
            string sugar = "100%", string ice = "100%")
        {
            if (quantity < 1)
                quantity = 1;

            var product = db.Products.Find(id);

            if (product == null)
                return HttpNotFound();

            if (product.Quantity <= 0)
            {
                TempData["Message"] = "Sản phẩm đã hết hàng!";
                return RedirectToAction("Details", "Product",
                    new { id = id });
            }

            var cart = Session["Cart"] as List<CartItem>;

            if (cart == null)
            {
                cart = new List<CartItem>();
            }

            var item = cart.FirstOrDefault(x => x.ProductID == id &&
                x.Sugar == sugar && x.Ice == ice);

            int currentQuantity = cart.Where(x => x.ProductID == id)
                .Sum(x => x.Quantity);

            if (currentQuantity + quantity > product.Quantity)
            {
                TempData["Message"] = "Số lượng vượt quá hàng tồn kho!";
                return RedirectToAction("Details", "Product",
                    new { id = id });
            }

            if (item != null)
            {
                item.Quantity += quantity;
                item.Price = product.Price;
                item.ProductName = product.ProductName;
                item.Image = product.Image;
            }
            else
            {
                cart.Add(new CartItem
                {
                    ProductID = product.ProductID,
                    ProductName = product.ProductName,
                    Price = product.Price,
                    Quantity = quantity,
                    Image = product.Image,
                    Sugar = sugar,
                    Ice = ice
                });
            }

            Session["Cart"] = cart;

            TempData["Message"] = "Đã thêm sản phẩm vào giỏ hàng!";

            return RedirectToAction("Index");
        }

        // Xóa sản phẩm khỏi giỏ hàng
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Remove(int id, string sugar, string ice)
        {
            var cart = Session["Cart"] as List<CartItem>;

            if (cart != null)
            {
                var item = cart.FirstOrDefault(x => x.ProductID == id &&
                    x.Sugar == sugar && x.Ice == ice);

                if (item != null)
                {
                    cart.Remove(item);
                }

                Session["Cart"] = cart;
            }

            TempData["Message"] = "Đã xóa sản phẩm khỏi giỏ hàng!";

            return RedirectToAction("Index");
        }

        // Hiển thị trang thanh toán
        public ActionResult Checkout()
        {
            var cart = Session["Cart"] as List<CartItem>;

            if (cart == null || !cart.Any())
            {
                TempData["Message"] = "Giỏ hàng đang trống!";
                return RedirectToAction("Index");
            }

            return View(new CheckoutViewModel());
        }

        // Xử lý đặt hàng
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Checkout(CheckoutViewModel model)
        {
            var cart = Session["Cart"] as List<CartItem>;

            if (cart == null || !cart.Any())
            {
                TempData["Message"] = "Giỏ hàng đang trống!";
                return RedirectToAction("Index");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // Chuẩn hóa dữ liệu nhập
            model.FullName = model.FullName.Trim();
            model.Phone = model.Phone.Trim();
            model.Email = string.IsNullOrWhiteSpace(model.Email)
                ? null
                : model.Email.Trim();
            model.Address = model.Address.Trim();

            // Chỉ chấp nhận phương thức thanh toán hợp lệ
            if (model.PaymentMethod != "COD" &&
                model.PaymentMethod != "Tiền mặt")
            {
                ModelState.AddModelError(
                    "PaymentMethod",
                    "Phương thức thanh toán không hợp lệ!");

                return View(model);
            }

            using (var transaction = db.Database.BeginTransaction())
            {
                try
                {
                    var orderProducts = new List<Product>();
                    decimal total = 0;

                    // Kiểm tra sản phẩm và số lượng tồn kho
                    foreach (var item in cart)
                    {
                        var product = db.Products.Find(item.ProductID);

                        if (product == null || item.Quantity < 1 ||
                            product.Quantity < cart.Where(x => x.ProductID == item.ProductID)
                                .Sum(x => x.Quantity))
                        {
                            transaction.Rollback();

                            TempData["Message"] =
                                "Sản phẩm không còn đủ số lượng. Vui lòng kiểm tra lại giỏ hàng!";

                            return RedirectToAction("Index");
                        }

                        orderProducts.Add(product);

                        total += product.Price * item.Quantity;
                    }

                    // Tìm khách hàng theo số điện thoại
                    var customer = db.Customers.FirstOrDefault(
                        c => c.Phone == model.Phone);

                    if (customer == null)
                    {
                        customer = new Customer
                        {
                            FullName = model.FullName,
                            Phone = model.Phone,
                            Email = model.Email,
                            Address = model.Address
                        };

                        db.Customers.Add(customer);
                        db.SaveChanges();
                    }
                    else
                    {
                        customer.FullName = model.FullName;
                        customer.Email = model.Email;
                        customer.Address = model.Address;

                        db.SaveChanges();
                    }

                    // Tạo đơn hàng
                    var order = new Order
                    {
                        CustomerID = customer.CustomerID,
                        OrderDate = DateTime.Now,
                        TotalAmount = total,
                        Status = "Chờ xác nhận",
                        StockDeducted = false
                    };

                    db.Orders.Add(order);
                    db.SaveChanges();

                    // Lưu chi tiết đơn hàng
                    foreach (var item in cart)
                    {
                        var product = orderProducts.First(
                            p => p.ProductID == item.ProductID);

                        var detail = new OrderDetail
                        {
                            OrderID = order.OrderID,
                            ProductID = product.ProductID,
                            Quantity = item.Quantity,
                            UnitPrice = product.Price,
                            Sugar = item.Sugar,
                            Ice = item.Ice
                        };

                        db.OrderDetails.Add(detail);
                    }

                    // Lưu thông tin thanh toán
                    var payment = new Payment
                    {
                        OrderID = order.OrderID,
                        PaymentMethod = model.PaymentMethod,
                        PaymentDate = null,
                        PaymentStatus = "Chưa thanh toán"
                    };

                    db.Payments.Add(payment);

                    db.SaveChanges();

                    // Hoàn tất giao dịch
                    transaction.Commit();

                    // Lưu mã đơn hàng vừa đặt vào Session
                    Session["LastOrderID"] = order.OrderID;

                    // Xóa giỏ hàng sau khi đặt hàng thành công
                    Session["Cart"] = null;

                    return RedirectToAction(
                        "Invoice",
                        new { id = order.OrderID });
                }
                catch
                {
                    transaction.Rollback();

                    ModelState.AddModelError(
                        "",
                        "Đặt hàng không thành công. Vui lòng thử lại!");

                    return View(model);
                }
            }
        }

        // Hiển thị hóa đơn - Có kiểm tra quyền truy cập
        public ActionResult Invoice(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(400);
            }

            // Kiểm tra mã hóa đơn có thuộc phiên đặt hàng hiện tại không
            if (Session["LastOrderID"] == null ||
                Convert.ToInt32(Session["LastOrderID"]) != id.Value)
            {
                // Trả về mã lỗi 403 và hiển thị trang riêng
                Response.StatusCode = 403;
                Response.TrySkipIisCustomErrors = true;

                return View("Forbidden");
            }

            var order = db.Orders
                .Include(o => o.Customer)
                .Include(o => o.OrderDetails.Select(d => d.Product))
                .Include(o => o.Payments)
                .FirstOrDefault(o => o.OrderID == id.Value);

            if (order == null)
            {
                return HttpNotFound();
            }

            return View(order);
        }

        // Giải phóng kết nối database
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