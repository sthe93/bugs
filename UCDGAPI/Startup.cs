#pragma warning disable S125
//using System;
//using System.Collections.Generic;
//using System.Linq;
//using System.Threading.Tasks;
//using AutoMapper;
//using Microsoft.AspNetCore.Builder;
//using Microsoft.AspNetCore.Hosting;
//using Microsoft.AspNetCore.HttpsPolicy;
//using Microsoft.AspNetCore.Mvc;
//using Microsoft.EntityFrameworkCore;
//using Microsoft.Extensions.Configuration;
//using Microsoft.Extensions.DependencyInjection;
//using Microsoft.Extensions.Hosting;
//using Microsoft.Extensions.Logging;
//using UCDG.Infrastructure.ExternalServices;
//using UCDG.Infrastructure.Helpers;
////using Swashbuckle.Swagger;
//using UCDG.Persistence;
//using UCDG.Persistence.Repositories;
//using UDCG.Application.Common;
//using UDCG.Application.Common.AppCircle.MessageStore;
//using UDCG.Application.Feature.Application.Interface;
//using UDCG.Application.Feature.ApplicationProject.Interface;
//using UDCG.Application.Feature.Emails.Interface;
//using UDCG.Application.Feature.PersistentSetting.Interface;
//using UDCG.Application.Feature.ProgressReport.Interface;
//using UDCG.Application.Feature.Project.Interface;
//using UDCG.Application.Feature.ProjectCycle.Interfaces;
//using UDCG.Application.Feature.Roles;
//using UDCG.Application.Feature.Roles.Interfaces;
//using UDCG.Application.Feature.SupportRequired.Interface;
//using UDCG.Application.Feature.Users.Services;
//using UDCG.Application.Interface;

//namespace UCDGAPI
//{
//    public class Startup
//    {
//public Startup(IConfiguration configuration)
//{
//    Configuration = configuration;
//}

//public IConfiguration Configuration { get; }

//// This method gets called by the runtime. Use this method to add services to the container.
//public void ConfigureServices(IServiceCollection services)
//{
//    services.AddControllers();
//    services.AddMvc();
//    ConfigureSwagger(services);

//    services.AddAutoMapper(typeof(AutoMapperProfiles));
//    services.AddScoped<IRoleRepository, RoleRepository>();
//    services.AddScoped<IUserRepository, UserRepository>();
//    services.AddScoped<IProjectCycleRepository, ProjectCycleRepository>();
//    services.AddScoped<IApplicationStatusRepository, ApplicationStatusRepository>();
//    services.AddScoped<IApplicationRepository, ApplicationsRepository>();
//    services.AddScoped<IProgressReportRepository, ProgressReportRepository>();
//    services.AddScoped<IDocumentRepository, DocumentRepository>();
//    services.AddScoped<IPaymentsRepository, PaymentsRepository>();
//    services.AddScoped<ICostCentreRepository, CostCentreRepository>();
//    services.AddScoped<ITemporaryAppointeesRepository, TemporaryAppointeesRepository>();
//    services.AddScoped<IProjectRepository, ProjectRepository>();
//    services.AddScoped<IApplicationProjectRepository, ApplicationsProjectsRepository>();
//    services.AddScoped<IApplicationSupportRequiredRepository, ApplicationsSupportRequiredRepository>();
//    services.AddScoped<IPersistentSettingsRepository, PersistentSettingsRepository>();
//    services.AddScoped<IStaffAd, StaffAd>();
//    services.AddScoped<IEmailSentRepository, EmailSentRepository>();
//    services.AddScoped<IRequestSet, RequestSet>();
//    services.AddScoped<IAppLoggerSevice, AppLoggerSevice>();
//    services.AddScoped<IWorkFlowIntegration, WorkFlowIntegration>();
//    services.AddScoped<IDocumentSignOffRepository, DocumentSignOffRepository>();
//    services.AddScoped<IRequest, Request>();
//    services.AddScoped<INotificationService, NotificationService>();
//    services.AddScoped<IExternalRequestHelper, ExternalRequestHelper>();
//    services.AddScoped<IWorkFlowIntegrationService, WorkFlowIntegrationService>();
//  //  services.AddScoped<IUCDGDbContext, UCDGDbContext>();

//    services.Configure<ApiIntegrationCircleModel>(Configuration.GetSection("IntegrationCircleAPI"));
//    services.Configure<ApiInfoModel>(Configuration.GetSection("AppCircleAPI"));
//    services.Configure<ApiWorkflowAPIModel>(Configuration.GetSection("WorkflowAPI"));
//    services.Configure<ApiIntegrationCircleAPICostCentreModel>(Configuration.GetSection("IntegrationCircleAPICostCentre"));

//    services.AddDbContext<UCDGDbContext>(options =>
//                 options.UseSqlServer(Configuration.GetConnectionString("UCDGDBConnection"), o => o.MigrationsAssembly("UCDG.Persistence")));
//    //services.AddDbContext<UCDGDbContext>(options => 
//    //{
//    //    options.UseSqlServer(Configuration.GetConnectionString("UCDGDBConnection"), o => o.MigrationsAssembly("UCDG.Persistence"));
//    //});
//}
//private static void ConfigureSwagger(IServiceCollection services)
//{
//    services.AddSwaggerGen(o =>
//    {
//        o.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo { Title = "UCDG API", Description = "UCDG ASP.NET CORE 3.1 API<br/>UCDG API used to" });
//    });
//}

//// This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
//public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
//{
//    if (env.IsDevelopment())
//    {
//        app.UseDeveloperExceptionPage();
//    }


//    app.UseHttpsRedirection();

//    app.UseRouting();

//    app.UseAuthorization();

//    app.UseEndpoints(endpoints =>
//    {
//        endpoints.MapControllers();
//    });
//    app.UseSwagger();
//    var swaggerEndPoint = Configuration.GetSection("AppSettings:SwaggerEndPoint").Value;
//    app.UseSwaggerUI(c =>
//    {
//        c.SwaggerEndpoint(swaggerEndPoint, "UCDGAPI");
//    });

//}
//    }
//}
#pragma warning restore S125