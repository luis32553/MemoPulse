using MemoPulse.Data;
using Microsoft.AspNetCore.Mvc;

namespace MemoPulse.Controllers;

public class SmartController : Controller
{
    public IActionResult Index() => View();
}
