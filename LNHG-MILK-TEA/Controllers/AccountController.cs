using System;
using System.Linq;
using System.Text;
using System.Web.Mvc;
using System.Security.Cryptography;
using LNHG_MILK_TEA.Models;

namespace LNHG_MILK_TEA.Controllers
{
    public class AccountController : Controller
    {
        private MilkTeaContext db = new MilkTeaContext();

        // ==============================
        // DANG NHAP - GET
        // ==============================
        public ActionResult Login()
        {
            return View();
        }

        // ==============================
        // DANG NHAP - POST
        // ==============================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Login(string username, string password)
        {
            if (string.IsNullOrWhiteSpace(username) ||
                string.IsNullOrWhiteSpace(password))
            {
                ViewBag.Error =
                    "Vui lòng nhập đầy đủ tài khoản và mật khẩu!";

                return View();
            }

            username = username.Trim();

            var user = db.Users.FirstOrDefault(
                x => x.Username == username
            );

            if (user == null ||
                !VerifyPassword(user.PasswordHash, password))
            {
                ViewBag.Error =
                    "Tài khoản hoặc mật khẩu không chính xác!";

                return View();
            }

            // LUU THONG TIN PHIEN DANG NHAP
            Session["UserID"] = user.UserID;
            Session["Username"] = user.Username;
            Session["Role"] = user.Role;

            return RedirectToAction("Index", "Home");
        }

        // ==============================
        // DANG KY - GET
        // ==============================
        public ActionResult Register()
        {
            return View();
        }

        // ==============================
        // DANG KY - POST
        // ==============================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Register(RegisterViewModel model)
        {
            if (model == null)
                return new HttpStatusCodeResult(400);

            if (!ModelState.IsValid)
                return View(model);

            model.Username = model.Username.Trim();
            model.Phone = model.Phone.Trim();

            // KIEM TRA TEN DANG NHAP
            if (db.Users.Any(x => x.Username == model.Username))
            {
                ModelState.AddModelError(
                    "Username",
                    "Tên đăng nhập đã tồn tại!"
                );

                return View(model);
            }

            // KIEM TRA SO DIEN THOAI
            if (db.Customers.Any(x => x.Phone == model.Phone))
            {
                ModelState.AddModelError(
                    "Phone",
                    "Số điện thoại đã được sử dụng!"
                );

                return View(model);
            }

            using (var transaction = db.Database.BeginTransaction())
            {
                try
                {
                    // TAO KHACH HANG
                    var customer = new Customer
                    {
                        FullName = model.FullName.Trim(),
                        Phone = model.Phone,
                        Email = string.IsNullOrWhiteSpace(model.Email)
                            ? null : model.Email.Trim(),
                        Address = model.Address.Trim()
                    };

                    db.Customers.Add(customer);
                    db.SaveChanges();

                    // TAO TAI KHOAN
                    var user = new User
                    {
                        Username = model.Username,
                        PasswordHash = CreatePasswordHash(model.Password),
                        Role = "Customer",
                        CustomerID = customer.CustomerID
                    };

                    db.Users.Add(user);
                    db.SaveChanges();

                    transaction.Commit();

                    TempData["Message"] =
                        "Đăng ký thành công! Vui lòng đăng nhập.";

                    return RedirectToAction("Login");
                }
                catch
                {
                    transaction.Rollback();

                    ModelState.AddModelError(
                        "",
                        "Đăng ký không thành công. Vui lòng thử lại!"
                    );

                    return View(model);
                }
            }
        }

        // ==============================
        // TAO MAT KHAU MA HOA PBKDF2
        // ==============================
        private string CreatePasswordHash(string password)
        {
            byte[] salt = new byte[16];

            using (var random = new RNGCryptoServiceProvider())
            {
                random.GetBytes(salt);
            }

            int iterations = 100000;
            uint prf = 2;

            byte[] subkey = Pbkdf2(
                Encoding.UTF8.GetBytes(password),
                salt,
                iterations,
                32,
                prf
            );

            byte[] output =
                new byte[13 + salt.Length + subkey.Length];

            output[0] = 0x01;

            WriteUInt32(output, 1, prf);
            WriteUInt32(output, 5, (uint)iterations);
            WriteUInt32(output, 9, (uint)salt.Length);

            Buffer.BlockCopy(
                salt, 0, output, 13, salt.Length
            );

            Buffer.BlockCopy(
                subkey, 0,
                output, 13 + salt.Length,
                subkey.Length
            );

            return Convert.ToBase64String(output);
        }

        // ==============================
        // KIEM TRA MAT KHAU
        // ==============================
        private bool VerifyPassword(
            string hashedPassword,
            string password)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(hashedPassword))
                    return false;

                byte[] data =
                    Convert.FromBase64String(hashedPassword);

                if (data.Length < 13 || data[0] != 0x01)
                    return false;

                uint prf = ReadUInt32(data, 1);
                uint iterations = ReadUInt32(data, 5);
                uint saltLength = ReadUInt32(data, 9);

                if (iterations == 0 ||
                    iterations > 2000000 ||
                    saltLength == 0 ||
                    saltLength > (uint)(data.Length - 13))
                    return false;

                int saltStart = 13;

                int subkeyStart =
                    saltStart + (int)saltLength;

                int subkeyLength =
                    data.Length - subkeyStart;

                if (subkeyLength <= 0)
                    return false;

                byte[] salt = new byte[(int)saltLength];

                byte[] expectedSubkey =
                    new byte[subkeyLength];

                Buffer.BlockCopy(
                    data, saltStart,
                    salt, 0,
                    salt.Length
                );

                Buffer.BlockCopy(
                    data, subkeyStart,
                    expectedSubkey, 0,
                    subkeyLength
                );

                byte[] actualSubkey = Pbkdf2(
                    Encoding.UTF8.GetBytes(password),
                    salt,
                    (int)iterations,
                    subkeyLength,
                    prf
                );

                return FixedTimeEquals(
                    actualSubkey,
                    expectedSubkey
                );
            }
            catch
            {
                return false;
            }
        }

        // ==============================
        // HAM PBKDF2
        // ==============================
        private byte[] Pbkdf2(
            byte[] password,
            byte[] salt,
            int iterations,
            int outputLength,
            uint prf)
        {
            HMAC hmac;

            if (prf == 0)
                hmac = new HMACSHA1(password);
            else if (prf == 1)
                hmac = new HMACSHA256(password);
            else if (prf == 2)
                hmac = new HMACSHA512(password);
            else
                throw new Exception("PRF không được hỗ trợ.");

            using (hmac)
            {
                int hashLength = hmac.HashSize / 8;

                int blockCount =
                    (outputLength + hashLength - 1)
                    / hashLength;

                byte[] output =
                    new byte[outputLength];

                byte[] saltBlock =
                    new byte[salt.Length + 4];

                Buffer.BlockCopy(
                    salt, 0,
                    saltBlock, 0,
                    salt.Length
                );

                int outputOffset = 0;

                for (int block = 1;
                    block <= blockCount;
                    block++)
                {
                    WriteUInt32(
                        saltBlock,
                        salt.Length,
                        (uint)block
                    );

                    byte[] u =
                        hmac.ComputeHash(saltBlock);

                    byte[] result =
                        (byte[])u.Clone();

                    for (int i = 1; i < iterations; i++)
                    {
                        u = hmac.ComputeHash(u);

                        for (int j = 0; j < result.Length; j++)
                        {
                            result[j] ^= u[j];
                        }
                    }

                    int bytesToCopy = Math.Min(
                        hashLength,
                        outputLength - outputOffset
                    );

                    Buffer.BlockCopy(
                        result, 0,
                        output, outputOffset,
                        bytesToCopy
                    );

                    outputOffset += bytesToCopy;
                }

                return output;
            }
        }

        // ==============================
        // DOC UINT32
        // ==============================
        private uint ReadUInt32(
            byte[] data,
            int offset)
        {
            return ((uint)data[offset] << 24) |
                   ((uint)data[offset + 1] << 16) |
                   ((uint)data[offset + 2] << 8) |
                   data[offset + 3];
        }

        // ==============================
        // GHI UINT32
        // ==============================
        private void WriteUInt32(
            byte[] data,
            int offset,
            uint value)
        {
            data[offset] = (byte)(value >> 24);
            data[offset + 1] = (byte)(value >> 16);
            data[offset + 2] = (byte)(value >> 8);
            data[offset + 3] = (byte)value;
        }

        // ==============================
        // SO SANH MAT KHAU AN TOAN
        // ==============================
        private bool FixedTimeEquals(
            byte[] a,
            byte[] b)
        {
            if (a == null || b == null ||
                a.Length != b.Length)
                return false;

            int difference = 0;

            for (int i = 0; i < a.Length; i++)
            {
                difference |= a[i] ^ b[i];
            }

            return difference == 0;
        }

        // ==============================
        // DANG XUAT - POST
        // ==============================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Logout()
        {
            Session.Clear();
            Session.Abandon();

            return RedirectToAction("Login");
        }
    }
}