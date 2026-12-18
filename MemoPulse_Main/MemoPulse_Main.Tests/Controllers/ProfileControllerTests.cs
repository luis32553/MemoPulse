using MemoPulse.Controllers;
using MemoPulse.Services;
using MemoPulse.ViewModels;
using MemoPulse_Main.Tests.TestHelpers;
using Microsoft.AspNetCore.Mvc;

namespace MemoPulse_Main.Tests.Controllers;

public class ProfileControllerTests
{
    [Fact]
    public async Task Index_SetsIsEditingBasedOnSavedName()
    {
        using var scope = new TestDbScope();
        var profileSvc = new ProfileService(scope.Context);
        var controller = new ProfileController(profileSvc).WithHttpAndTempData();

        var emptyView = Assert.IsType<ViewResult>(await controller.Index());
        var emptyVm = Assert.IsType<ProfileVm>(emptyView.Model);
        Assert.Equal("", emptyVm.Name);
        Assert.True(emptyVm.IsEditing);

        await profileSvc.SaveNameAsync("Casey");
        var populatedView = Assert.IsType<ViewResult>(await controller.Index());
        var populatedVm = Assert.IsType<ProfileVm>(populatedView.Model);
        Assert.Equal("Casey", populatedVm.Name);
        Assert.False(populatedVm.IsEditing);
    }

    [Fact]
    public async Task Edit_ReturnsIndexViewWithIsEditingTrue()
    {
        using var scope = new TestDbScope();
        var profileSvc = new ProfileService(scope.Context);
        await profileSvc.SaveNameAsync("Casey");
        var controller = new ProfileController(profileSvc).WithHttpAndTempData();

        var view = Assert.IsType<ViewResult>(await controller.Edit());
        Assert.Equal("Index", view.ViewName);
        var vm = Assert.IsType<ProfileVm>(view.Model);
        Assert.Equal("Casey", vm.Name);
        Assert.True(vm.IsEditing);
    }

    [Fact]
    public async Task Save_ValidatesModelStateAndPersistsName()
    {
        using var scope = new TestDbScope();
        var profileSvc = new ProfileService(scope.Context);
        var controller = new ProfileController(profileSvc).WithHttpAndTempData();

        controller.ModelState.AddModelError("Name", "Required");
        var invalidRes = await controller.Save(new ProfileVm { Name = "  " });
        var invalidView = Assert.IsType<ViewResult>(invalidRes);
        Assert.Equal("Index", invalidView.ViewName);
        Assert.True(Assert.IsType<ProfileVm>(invalidView.Model).IsEditing);

        controller.ModelState.Clear();
        var validRes = await controller.Save(new ProfileVm { Name = "  Jordan " });
        var redirect = Assert.IsType<RedirectToActionResult>(validRes);
        Assert.Equal("Today", redirect.ControllerName);
        Assert.Equal("Index", redirect.ActionName);
        Assert.Equal("Profile saved.", controller.TempData["Msg"]);
        Assert.Equal("Jordan", await profileSvc.GetNameAsync());
    }
}
