using Microsoft.Extensions.Configuration;
using PayPalCheckoutSdk.Core;
using PayPalCheckoutSdk.Orders;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace FINAL.Services
{
    public class PayPalService
    {
        private readonly PayPalHttpClient _client;
        private readonly IConfiguration _configuration;

        public PayPalService(IConfiguration configuration)
        {
            _configuration = configuration;
            var environment = new SandboxEnvironment(
                _configuration["PayPal:ClientId"],
                _configuration["PayPal:ClientSecret"]);

            _client = new PayPalHttpClient(environment);
        }

        public async Task<string> CreateOrder(decimal amount, string bookingId, string returnUrl, string cancelUrl)
        {
            var orderRequest = new OrderRequest()
            {
                CheckoutPaymentIntent = "CAPTURE",
                ApplicationContext = new ApplicationContext
                {
                    ReturnUrl = returnUrl,
                    CancelUrl = cancelUrl
                },
                PurchaseUnits = new List<PurchaseUnitRequest>
                {
                    new PurchaseUnitRequest
                    {
                        ReferenceId = bookingId, // Mã đơn hàng của mình
                        AmountWithBreakdown = new AmountWithBreakdown
                        {
                            CurrencyCode = "USD", // PayPal Sandbox thường dùng USD, nếu dùng VND cần chia tỷ giá
                            Value = (amount / 24000).ToString("F2") // Giả sử tỷ giá 24.000
                        }
                    }
                }
            };

            var request = new OrdersCreateRequest();
            request.Prefer("return=representation");
            request.RequestBody(orderRequest);

            var response = await _client.Execute(request);
            var result = response.Result<Order>();

            // Lấy link approve để redirect người dùng
            foreach (var link in result.Links)
            {
                if (link.Rel.Equals("approve", System.StringComparison.OrdinalIgnoreCase))
                {
                    return link.Href;
                }
            }

            return null;
        }

        public async Task<bool> CaptureOrder(string orderId)
        {
            var request = new OrdersCaptureRequest(orderId);
            request.RequestBody(new OrderActionRequest());

            try
            {
                var response = await _client.Execute(request);
                var result = response.Result<Order>();
                return result.Status == "COMPLETED";
            }
            catch
            {
                return false;
            }
        }
    }
}