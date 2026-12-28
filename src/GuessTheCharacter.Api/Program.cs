using System.Text;
using System.Text.Json.Serialization;
using GuessTheCharacter.Api.Middleware;
using GuessTheCharacter.Api.Security;
using GuessTheCharacter.Infrastructure;
using GuessTheCharacter.Infrastructure.Options;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.AddGuessTheCharacterCore(builder.Configuration);
builder.Services.AddSingleton<AuthCookieManager>();

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.AddCors();
builder.Services
    .AddOptions<Microsoft.AspNetCore.Cors.Infrastructure.CorsOptions>()
    .Configure<IOptions<AuthOptions>>((corsOptions, authOptions) =>
    {
        corsOptions.AddPolicy("AuthorizedWebClient", policy =>
        {
            policy
                .WithOrigins(authOptions.Value.AllowedOrigins)
                .AllowCredentials()
                .WithHeaders("Content-Type", AuthCookieNames.CsrfHeader)
                .WithMethods("GET", "POST", "PUT", "DELETE", "OPTIONS");
        });
    });

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

builder.Services
    .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<AuthOptions>>((jwtOptions, authOptionsAccessor) =>
    {
        AuthOptions authOptions = authOptionsAccessor.Value;
        byte[] keyBytes = Encoding.UTF8.GetBytes(authOptions.JwtSigningKey);
        if (keyBytes.Length < 32)
        {
            throw new InvalidOperationException("Auth:JwtSigningKey must be configured with at least 32 bytes.");
        }

        jwtOptions.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = authOptions.JwtIssuer,
            ValidateAudience = true,
            ValidAudience = authOptions.JwtAudience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(keyBytes),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(15)
        };

        jwtOptions.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                if (context.Request.Cookies.TryGetValue(AuthCookieNames.AccessToken, out string? cookieToken)
                    && !string.IsNullOrWhiteSpace(cookieToken))
                {
                    context.Token = cookieToken;
                }

                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();

WebApplication app = builder.Build();

app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseMiddleware<DomainExceptionMiddleware>();
app.UseCors("AuthorizedWebClient");
app.UseMiddleware<ClientOriginAndCsrfMiddleware>();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program
{
}
