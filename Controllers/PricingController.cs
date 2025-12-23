using Microsoft.AspNetCore.Mvc;
using EmailAIReplyAssistant.Core.Services;

namespace EmailAIReplyAssistant.Controllers
{
    [Route("pricing")]
    public class PricingController : Controller
    {
        private readonly ISubscriptionService _subscriptionService;
        private readonly ILogger<PricingController> _logger;

        public PricingController(
            ISubscriptionService subscriptionService,
            ILogger<PricingController> logger)
        {
            _subscriptionService = subscriptionService;
            _logger = logger;
        }

        [HttpGet("")]
        [HttpGet("index")]
        public IActionResult Index()
        {
            return View();
        }
    }
}

