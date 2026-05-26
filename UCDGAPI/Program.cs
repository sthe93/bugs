
using AutoMapper;
using FluentValidation.AspNetCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using System;
using System.Text;
using System.Text.Json.Serialization;
using UCDG.Application.Interface;
using UCDG.Domain.Entities;
using UCDG.Infrastructure.ApplicationsAdmin;
using UCDG.Infrastructure.ExternalServices;
using UCDG.Infrastructure.Helpers;
using UCDG.Infrastructure.Interfaces;
using UCDG.Infrastructure.WorkerServices;
using UCDG.Persistence;
using UCDG.Persistence.Repositories;
using UDCG.Application.Common;
using UDCG.Application.Common.AppCircle.MessageStore;
using UDCG.Application.Common.AppCircle.UserStore;
using UDCG.Application.Feature.Application;
using UDCG.Application.Feature.Application.Interface;
using UDCG.Application.Feature.ApplicationProject.Interface;
using UDCG.Application.Feature.ApplicationsAdmin.Interface;
using UDCG.Application.Feature.ApplicationsDashboard.Interface;
using UDCG.Application.Feature.Emails.Interface;
using UDCG.Application.Feature.FundingCalls.BudgetCalculationWorker;
using UDCG.Application.Feature.FundingCalls.FundReallocationWorker;
using UDCG.Application.Feature.FundingCalls.UpdateFundingCallStatusWorker;
using UDCG.Application.Feature.PersistentSetting.Interface;
using UDCG.Application.Feature.ProgressReport.Interface;
using UDCG.Application.Feature.Project.Interface;
using UDCG.Application.Feature.ProjectCycle.Interfaces;
using UDCG.Application.Feature.Roles.Interfaces;
using UDCG.Application.Feature.SupportRequired.Interface;
using UDCG.Application.Feature.Users.Services;
using UDCG.Application.Interface;


var builder = WebApplication.CreateBuilder(args);


builder.Services.AddControllers();
builder.Services.AddMvc();


builder.Services.AddControllers();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen();


var key = System.Text.Encoding.ASCII.GetBytes(builder.Configuration.GetSection("AppSettings:Token").Value ?? string.Empty);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opt =>
    {
        opt.TokenValidationParameters = new TokenValidationParameters
        {
            IssuerSigningKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(builder.Configuration["AppSettings:Key"])
        ),
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["AppSettings:Issurer"],
            ValidateAudience = true,
            ValidAudience = builder.Configuration["AppSettings:Audience"],
            ValidateLifetime = true
        };
    });

//REGISTERING POLICIES

builder.Services.AddControllers().AddJsonOptions(x =>
    x.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles);

//var mappingConfig = new MapperConfiguration(mc =>
//{
//    mc.AddProfile(new AutoMapperProfiles());
//});

//var mapper = mappingConfig.CreateMapper();
//builder.Services.AddSingleton(mapper);


builder.Services.AddFluentValidation(conf =>
{

    conf.RegisterValidatorsFromAssembly(typeof(Program).Assembly);

    conf.AutomaticValidationEnabled = false;
});

builder.Services.AddAutoMapper(typeof(AutoMapperProfiles));
builder.Services.AddTransient<IRoleRepository, RoleRepository>();
builder.Services.AddTransient<IUserRepository, UserRepository>();
builder.Services.AddTransient<IProjectCycleRepository, ProjectCycleRepository>();
builder.Services.AddTransient<IApplicationStatusRepository, ApplicationStatusRepository>();
builder.Services.AddTransient<IApplicationRepository, ApplicationsRepository>();
builder.Services.AddTransient<IProgressReportRepository, ProgressReportRepository>();
builder.Services.AddTransient<IDocumentRepository, DocumentRepository>();
builder.Services.AddTransient<IPaymentsRepository, PaymentsRepository>();
builder.Services.AddTransient<ICostCentreRepository, CostCentreRepository>();
builder.Services.AddTransient<ITemporaryAppointeesRepository, TemporaryAppointeesRepository>();
builder.Services.AddTransient<IProjectRepository, ProjectRepository>();
builder.Services.AddTransient<IApplicationProjectRepository, ApplicationsProjectsRepository>();
builder.Services.AddTransient<IApplicationSupportRequiredRepository, ApplicationsSupportRequiredRepository>();
builder.Services.AddTransient<IPersistentSettingsRepository, PersistentSettingsRepository>();
builder.Services.AddTransient<IStaffAd, StaffAd>();
builder.Services.AddTransient<IEmailSentRepository, EmailSentRepository>();
builder.Services.AddTransient<IRequestSet, RequestSet>();
builder.Services.AddTransient<IAppLoggerSevice, AppLoggerSevice>();
builder.Services.AddTransient<IWorkFlowIntegration, WorkFlowIntegration>();
builder.Services.AddTransient<IDocumentSignOffRepository, DocumentSignOffRepository>();
builder.Services.AddTransient<IRequest, Request>();
builder.Services.AddTransient<INotificationService, NotificationService>();
builder.Services.AddTransient<IExternalRequestHelper, ExternalRequestHelper>();
builder.Services.AddTransient<IWorkFlowIntegrationService, WorkFlowIntegrationService>();
builder.Services.AddTransient<IUserService, UserService>();
builder.Services.AddTransient<IAppCircleService, AppCircleService>();
builder.Services.AddTransient<IHttpClientService, HttpClientService>();
builder.Services.AddTransient<IApplicationsDashboardRepository, ApplicationsDashboardRepository>();
builder.Services.AddScoped<IApproverRefreshService, ApproverRefreshService>();
builder.Services.AddTransient<LinkUserMotivationLetter, LinkUserMotivationLetter>();
builder.Services.AddTransient<IUserStoreUserRepository, UserStoreUserRepository>();
builder.Services.AddHttpClient();
builder.Services.AddTransient<IIntegrationCircleService, IntegrationCircleService>();

builder.Services.Configure<ApiIntegrationCircleModel>(builder.Configuration.GetSection("IntegrationCircleAPI"));
builder.Configuration.GetSection("IntegrationCircleAPI");
builder.Services.Configure<ApiInfoModel>(builder.Configuration.GetSection("AppCircleAPI"));
builder.Configuration["AppCircleAPI:Username"] = Environment.GetEnvironmentVariable("APPCIRCLE_TOKEN_USER");
builder.Configuration["AppCircleAPI:Password"] = Environment.GetEnvironmentVariable("APPCIRCLE_TOKEN_PASSWORD");

builder.Services.Configure<ApiWorkflowAPIModel>(builder.Configuration.GetSection("WorkflowAPI"));
builder.Services.Configure<ApiIntegrationCircleAPICostCentreModel>(builder.Configuration.GetSection("IntegrationCircleAPICostCentre"));
builder.Services.AddScoped<IUserIdResolver, UserIdResolver>();
builder.Services.AddScoped<IApproverResolver, ApproverResolver>();
builder.Services.AddHostedService<ApproverRefreshWorker>();

//=============================================Worker Services=============================================

builder.Services.Configure<BudgetCalculationSettings>(builder.Configuration.GetSection("BudgetCalculationSettings"));
builder.Services.AddScoped<IBudgetCalculationService, BudgetCalculationService>();
builder.Services.AddHostedService<BudgetCalculationWorker>();

builder.Services.Configure<FundingCallFutureDatesSettings>(builder.Configuration.GetSection("FundingCallFutureDatesSettings"));
builder.Services.AddScoped<IFundingCallFutureDatesService, FundingCallFutureDatesService>();
builder.Services.AddHostedService<FundingCallFutureDatesWorker>();

builder.Services.Configure<FundReallocationSettings>(builder.Configuration.GetSection("FundReallocationSettings"));
builder.Services.AddScoped<IFundReallocationService, FundReallocationService>();
builder.Services.AddHostedService<FundReallocationWorker>();

//=========================================================================================================

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .WriteTo.Console()
    .WriteTo.File(
        path: "Logs/log-.txt",
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 7
    )
    .CreateLogger();

// Replace default logging
builder.Host.UseSerilog();


builder.Services.AddDbContext<UCDGDbContext>(options =>
             options.UseSqlServer(Environment.GetEnvironmentVariable("UCDP_DB_CONNECTION"), o => o.MigrationsAssembly("UCDG.Persistence")));

builder.Services.AddDbContext<UserStoreDbContext>(options =>
    options.UseSqlServer(
        Environment.GetEnvironmentVariable("USERSTORE_DB_CONNECTION")
    ));

var app = builder.Build();


var swaggerEndPoint = builder.Configuration.GetSection("AppSettings:SwaggerEndPoint").Value;

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment() || app.Environment.EnvironmentName == "QA")
{
    app.UseSwagger();
    app.UseSwaggerUI(c => { c.SwaggerEndpoint(swaggerEndPoint, "UCDGAPI"); });
}
else
{
    app.Use(async (context, next) =>
    {
        var secret = context.Request.Headers["X-Gateway-Secret"];
        if (secret != "26283ef0-5060-41c6-9f6c-8aa5de2bc3a1")
        {
            context.Response.StatusCode = 403;
            await context.Response.WriteAsync("Forbidden");
            return;
        }
        await next();
    });
}

app.UseHttpsRedirection();

app.UseRouting();

app.UseAuthentication();

app.UseAuthorization();

app.MapControllers();

app.Run();
