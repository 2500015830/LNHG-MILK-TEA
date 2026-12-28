namespace LNHG_MILK_TEA.Models
{
    public class CartItem
    {
        public int ProductID { get; set; }
        public string ProductName { get; set; }
        public decimal Price { get; set; }
        public int Quantity { get; set; }
        public string Image { get; set; }
        public string Sugar { get; set; }
        public string Ice { get; set; }

        public decimal Total
        {
            get { return Price * Quantity; }
        }
    }
}