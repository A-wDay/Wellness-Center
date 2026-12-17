using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WellnessCenterManagementSystem.Data;
using WellnessCenterManagementSystem.Models;
using WellnessCenterManagementSystem.Services;

namespace WellnessCenterManagementSystem.Tests;

public sealed class MemberAccountTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private ServiceProvider _serviceProvider = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContextFactory<ApplicationDbContext>(options => options.UseSqlite(_connection));
        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireUppercase = true;
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();

        _serviceProvider = services.BuildServiceProvider();
        await using var scope = _serviceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await dbContext.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await _serviceProvider.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task UpdateAsyncPersistsMemberAndIdentityChangesAndNewPassword()
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var memberAccountService = new MemberAccountService(userManager, dbContext);
        var user = await CreateMemberAsync(userManager, dbContext, "member@example.test", "CurrentPass1!");

        var result = await memberAccountService.UpdateAsync(
            user.Id,
            "Updated Member",
            "updated@example.test",
            "CurrentPass1!",
            "NewPassword2!");

        Assert.True(result.Succeeded);
        Assert.True(result.EmailChanged);

        var updatedUser = await userManager.FindByIdAsync(user.Id);
        var updatedMember = await dbContext.Members.SingleAsync(member => member.IdentityUserId == user.Id);
        Assert.NotNull(updatedUser);
        Assert.Equal("Updated Member", updatedUser.FullName);
        Assert.Equal("updated@example.test", updatedUser.Email);
        Assert.Equal("updated@example.test", updatedUser.UserName);
        Assert.Equal("Updated Member", updatedMember.Name);
        Assert.Equal("updated@example.test", updatedMember.Email);
        Assert.True(await userManager.CheckPasswordAsync(updatedUser, "NewPassword2!"));
        Assert.False(await userManager.CheckPasswordAsync(updatedUser, "CurrentPass1!"));
    }

    [Fact]
    public async Task UpdateAsyncRejectsIncorrectCurrentPasswordWithoutChangingProfile()
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var memberAccountService = new MemberAccountService(userManager, dbContext);
        var user = await CreateMemberAsync(userManager, dbContext, "member@example.test", "CurrentPass1!");

        var result = await memberAccountService.UpdateAsync(
            user.Id,
            "Changed Name",
            "changed@example.test",
            "wrong-password",
            "NewPassword2!");

        Assert.False(result.Succeeded);
        var unchangedUser = await userManager.FindByIdAsync(user.Id);
        var unchangedMember = await dbContext.Members.SingleAsync(member => member.IdentityUserId == user.Id);
        Assert.NotNull(unchangedUser);
        Assert.Equal("Member Name", unchangedUser.FullName);
        Assert.Equal("member@example.test", unchangedUser.Email);
        Assert.Equal("Member Name", unchangedMember.Name);
        Assert.Equal("member@example.test", unchangedMember.Email);
        Assert.True(await userManager.CheckPasswordAsync(unchangedUser, "CurrentPass1!"));
    }

    [Fact]
    public async Task UpdateAsyncRequiresCurrentPasswordWhenChangingEmail()
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var memberAccountService = new MemberAccountService(userManager, dbContext);
        var user = await CreateMemberAsync(userManager, dbContext, "member@example.test", "CurrentPass1!");

        var result = await memberAccountService.UpdateAsync(
            user.Id,
            "Changed Name",
            "changed@example.test",
            null,
            null);

        Assert.False(result.Succeeded);
        var unchangedMember = await dbContext.Members.SingleAsync(member => member.IdentityUserId == user.Id);
        Assert.Equal("Member Name", unchangedMember.Name);
        Assert.Equal("member@example.test", unchangedMember.Email);
    }

    [Fact]
    public async Task UpdateAsyncAllowsNameOnlyChangeWithoutCurrentPassword()
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var memberAccountService = new MemberAccountService(userManager, dbContext);
        var user = await CreateMemberAsync(userManager, dbContext, "member@example.test", "CurrentPass1!");

        var result = await memberAccountService.UpdateAsync(
            user.Id,
            "Updated Name",
            "member@example.test",
            null,
            null);

        Assert.True(result.Succeeded);
        Assert.False(result.EmailChanged);
        var updatedUser = await userManager.FindByIdAsync(user.Id);
        var updatedMember = await dbContext.Members.SingleAsync(member => member.IdentityUserId == user.Id);
        Assert.NotNull(updatedUser);
        Assert.Equal("Updated Name", updatedUser.FullName);
        Assert.Equal("Updated Name", updatedMember.Name);
    }

    private static async Task<ApplicationUser> CreateMemberAsync(
        UserManager<ApplicationUser> userManager,
        ApplicationDbContext dbContext,
        string email,
        string password)
    {
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = "Member Name"
        };
        var createResult = await userManager.CreateAsync(user, password);
        Assert.True(createResult.Succeeded, string.Join("; ", createResult.Errors.Select(error => error.Description)));

        dbContext.Members.Add(new Member
        {
            Name = user.FullName,
            Email = user.Email!,
            IdentityUserId = user.Id
        });
        await dbContext.SaveChangesAsync();
        return user;
    }
}
