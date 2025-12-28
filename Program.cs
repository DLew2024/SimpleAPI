
var builder = WebApplication.CreateBuilder(args);

var validTokens = new HashSet<string>(StringComparer.Ordinal)
{
    "token-test-123",
    "token-test-456"
};

builder.Services.AddControllersWithViews();
var app = builder.Build();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();



app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (Exception ex)
    {
        var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Unhandled exception for {Method} {Path}",
            context.Request.Method,
            context.Request.Path);

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/json";

        var errorResponse = new
        {
            error = "Internal server error."
        };

        await context.Response.WriteAsJsonAsync(errorResponse);
    }
});

app.Use(async (context, next) =>
{
    var authHeader = context.Request.Headers.Authorization.ToString();

    if (string.IsNullOrWhiteSpace(authHeader) ||
        !authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(new { error = "Unauthorized." });
        return;
    }

    var token = authHeader["Bearer ".Length..].Trim();

    if (!validTokens.Contains(token))
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(new { error = "Unauthorized." });
        return;
    }

    context.Items["Token"] = token;

    await next();
});

app.Use(async (context, next) =>
{
    var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();

    var start = DateTime.UtcNow;
    logger.LogInformation("Request {Method} {Path}", context.Request.Method, context.Request.Path);

    await next();

    var duration = DateTime.UtcNow - start;
    logger.LogInformation("Response {Status} {Method} {Path} in {Duration}ms",
        context.Response.StatusCode,
        context.Request.Method,
        context.Request.Path,
        duration.TotalMilliseconds);
});

app.UseRouting();
app.UseAuthorization();

var users = new List<User>();


app.MapGet("/users", () => Results.Ok(users));

app.MapGet("/users/{id:int}", (int id) =>
{
    var foundUser = users.FirstOrDefault(u => u.Id == id);
    return foundUser is not null ? Results.Ok(foundUser) : Results.NotFound("User not found.");
});

app.MapPost("/users", (CreateUserRequest request) =>
{
    if (string.IsNullOrWhiteSpace(request.Name))
        return Results.BadRequest("Name is required.");

    var newId = users.Count == 0 ? 1 : users.Max(u => u.Id) + 1;

    var user = new User { Id = newId, Name = request.Name };
    users.Add(user);

    return Results.Created($"/users/{user.Id}", user);

});

app.MapPut("/users/{id:int}", (int id, UpdateUserRequest request) =>
{
    if (string.IsNullOrWhiteSpace(request.Name))
        return Results.BadRequest("Name is required.");

    var existingUser = users.FirstOrDefault(u => u.Id == id);
    if (existingUser is null)
        return Results.NotFound("User not found.");


    existingUser.Name = request.Name;
    return Results.Ok(existingUser);
});

app.MapDelete("/users/{id:int}", (int id) =>
{
    var user = users.FirstOrDefault(u => u.Id == id);
    if (user is null)
    {
        return Results.NotFound("User not found.");
    }

    users.Remove(user);
    return Results.NoContent();
});


app.Run();




