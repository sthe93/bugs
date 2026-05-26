using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AutoMapper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using UCDG.Domain.Entities;
using UCDG.Persistence.Repositories;
using UDCG.Application.Common;
using UDCG.Application.Feature.Application.Resources;
using UDCG.Application.Feature.Notifications.Resources;
using UDCG.Application.Feature.Roles.Interfaces;
using UDCG.Application.Feature.Roles.Resources;
using UDCG.Application.Feature.Users.Resources;
using UDCG.Application.Interface;

namespace UCDGAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class UserController : ControllerBase
    {
        private readonly IUserRepository _useRepository;
        private readonly IMapper _mapper;
        private readonly IStaffAd _staffAd;
        private readonly IConfiguration _config;
        private readonly IAppLoggerSevice _appLoggerSevice;
        private readonly INotificationService _notificationService;
        private readonly ApiIntegrationCircleModel _options;
        private readonly ApiInfoModel _apiInfo;

        public UserController(IUserRepository userRepository, IMapper mapper, IStaffAd staffAd, IOptions<ApiIntegrationCircleModel> options,
            IOptions<ApiInfoModel> apiInfo, IConfiguration config, IAppLoggerSevice appLoggerSevice, INotificationService notificationService)
        {
            _useRepository = userRepository;
            _mapper = mapper;
            _staffAd = staffAd;
            _config = config;
            _appLoggerSevice = appLoggerSevice;
            _notificationService = notificationService;
            _options = options.Value;

            _staffAd.Options = _options;

            _apiInfo = apiInfo.Value;
            _notificationService.ApiInfo = _apiInfo;

            _staffAd.Environment = _config.GetSection("AppSettings:Environment").Value;
        }
        [HttpPost("/api/users/Login")]
        public async Task<IActionResult> Login(LoginResource model)
        {
            _staffAd.Options = _options;
            _useRepository.Username = _staffAd.Username = model.Username.Trim();
            _staffAd.Environment = _config.GetSection("AppSettings:Environment").Value;

            try
            {
                //_useRepository.SyncMecList();
                var results = await _staffAd.ValidateUsername();
                if (!results) return BadRequest("Error: Invalid Credentials");

                var res = await _staffAd.Authenticate(model.Username, model.Password);
                if (!res) return BadRequest("Error: Invalid Credentials");

                var userExists = await _useRepository.Exists();
                if (userExists)
                {
                   // var createdUser = await _useRepository.SyncProfile(model.Username);
                   // var user = await _useRepository.GetMyProfileDetails();

                    //if (user.UserRoles.Count < 1) return BadRequest("Error: Invalid Credentials");
                    if (!await _useRepository.IsUserActive()) return BadRequest("Error: Account deactivated");

                    return Ok();
                }

                var staffNumber = await _staffAd.GetStaffNumber(model.Username);
                if (string.IsNullOrEmpty(staffNumber) || staffNumber.Contains("Error"))
                    return BadRequest("Error: Invalid Credentials");

                var userdetails = _staffAd.GetUserOracleProfile(staffNumber, model.Username);
                if (userdetails == null)
                    return BadRequest("Invalid User");

                var newUser = _mapper.Map<UserStoreUser>(userdetails);
                //  var createdUser1 = await _useRepository.Add(newUser);
                // await _useRepository.AssignUserRole(createdUser1.UserId, "Applicant", createdUser1.UserId, DateTime.Now.AddYears(1));
                var newCreatedUser = new UserStoreUser();

                return newCreatedUser != null ? Ok(newCreatedUser) : BadRequest("Invalid User");
            }
            catch (Exception ex)
            {
              
                return BadRequest("An unexpected error occurred, please try again later.");
            }
        }


        //[HttpPost("/api/users/Login")]
        //public async Task<IActionResult> Login(LoginResource model)
        //{
        //    _staffAd.Options = _options;
        //    _useRepository.Username = _staffAd.Username = model.Username.Trim();
        //    _staffAd.Environment = _config.GetSection("AppSettings:Environment").Value;


        //    try
        //    {
        //        _useRepository.SyncMecList();

        //        var results = await _staffAd.ValidateUsername();

        //        if (!results)
        //            return BadRequest("Error: Invalid Credentials");

        //        var res = await _staffAd.Authenticate(model.Username, model.Password);
        //        if (!res)
        //            return BadRequest("Error: Invalid Credentials");

        //        var userExists = await _useRepository.Exists();

        //        if (userExists)
        //        {
        //            var createdUser = await _useRepository.SyncProfile(model.Username);

        //            var user = _useRepository.GetMyProfileDetails().Result;
        //            if (user.UserRoles.Count < 1)
        //                return BadRequest("Error: Invalid Credentials");
        //            if (!_useRepository.IsUserActive().Result)
        //                return BadRequest("Error: Account deactivated");

        //            return Ok(user);
        //        }
        //        var staffNumber = await _staffAd.GetStaffNumber(model.Username);
        //        if (staffNumber.Contains("Error"))
        //            return BadRequest("Error: Invalid Credentials");

        //        if (string.IsNullOrEmpty(staffNumber))
        //            return BadRequest("Error: Invalid Credentials");

        //        var userdetails = _staffAd.GetUserOracleProfile(staffNumber, model.Username);

        //        if (userdetails != null)
        //        {
        //            var newUser = _mapper.Map<User>(userdetails);
        //            var createdUser = await _useRepository.Add(newUser);
        //            await _useRepository.AssignUserRole(createdUser.UserId, "Applicant", createdUser.UserId, DateTime.Now.AddYears(1));
        //            var newCreatedUser = await _useRepository.GetMyProfileDetails();

        //            if (newCreatedUser != null)
        //            {
        //                return Ok(newCreatedUser);
        //            }
        //            else
        //            {
        //                return BadRequest("Invalid User");
        //            }

        //        }
        //        else
        //        {
        //            return BadRequest("Invalid User");
        //        }
        //    }
        //    catch (Exception ex)
        //    {
        //        return BadRequest(ex.Message);
        //    }

        //}
        private void SendEmail(string body)
        {

            var emailList = new List<MessageRecipient>
            {
                new MessageRecipient() { EmailAddress = "cmothekhe@uj.ac.za" },
                new MessageRecipient() { EmailAddress = "mjakisane@gmail.com" } ,
                new MessageRecipient() { EmailAddress = "kmasisi@uj.ac.za" }
            };

            var msg = new NotificationResourceModel()
            {
                MessageBody = body,
                Subject = "Successfuull Login",
                Sender = _config.GetSection("AppSettings:ApplicationEmail").Value,
                ClientApplication = _config.GetSection("AppSettings:ApplicationName").Value,
                MessageRecipient = emailList
            };

            _notificationService.SendAsync(msg);
        }

        [HttpGet("/api/users/GetMyProfile/{username}")]
        public async Task<IActionResult> GetUserProfile(string username)
        {
            _useRepository.Username = username;

            //_ = await _useRepository.SyncProfile(username);
            var results = await _useRepository.GetMyProfileDetails();

            return Ok(results);
        }

        [HttpPost("/api/users/UpdateMyProfile")]
        public async Task<IActionResult> UpdateMyProfile([FromBody] ReadUserResource readUserResource)
        {
            _useRepository.Username = readUserResource.Username;
            var results = await _useRepository.UpdateMyProfile(readUserResource);
            var updatedUser = _useRepository.GetMyProfileDetails().Result;
            return Ok(updatedUser);
        }

        [HttpPost("/api/users/confirmMyProfile/{username}")]
        public async Task<IActionResult> ConfirmMyProfile(string userName)
        {
            _staffAd.Options = _options;
            var readUsersResource = await _useRepository.ConfirmMyProfile(userName);

            _staffAd.Options = _options;
            return Ok(readUsersResource);


        }
        //TODO: to be refectored  CreateUserViceDean and CreateUserHOD are the same
        [HttpPost("/api/users/CreateUserHOD/{subordinateUsername}")]
        public async Task<string> CreateUserHOD(string subordinateUsername)
        {

            _useRepository.Username = subordinateUsername;
            var user = await _useRepository.GetMyProfileDetails();

            var username = await _staffAd.GetStaffUsername(user.LineManagerStaffNumber);
            try
            {
                _useRepository.Username = username;
                var userExists = await _useRepository.Exists();
                if (userExists)
                {
                    var userex = _useRepository.GetMyProfileDetails().Result;
                    // AssignUserRoles(userId, newRoles, createdById, expiryDate)
                    // var hodRole = await _useRepository.AssignUserRole(userex.UserId, "HOD", userex.UserId, DateTime.Now.AddYears(1));//HOD is also be applicant
                    var hodRole = await _useRepository.AssignRole(userex.UserId, "HOD", userex.UserId, DateTime.Now.AddYears(1));
                    var resl = await _useRepository.AssignRole(userex.UserId, "Applicant", userex.UserId, DateTime.Now.AddYears(1));
                }
                else
                {
                    var userdetails = _staffAd.GetUserOracleProfile(user.LineManagerStaffNumber, username);

                    var newUser = _mapper.Map<UserStoreUser>(userdetails);
                    var createdUser = await _useRepository.Add(newUser);
                    //var rr = await _useRepository.AssignUserRole(createdUser.UserId, "HOD", createdUser.UserId, DateTime.Now.AddYears(1));//HOD is also be applicant
                    var rr = await _useRepository.AssignRole(createdUser.UserId, "HOD", createdUser.UserId, DateTime.Now.AddYears(1));
                    var resl = await _useRepository.AssignRole(createdUser.UserId, "Applicant", createdUser.UserId, DateTime.Now.AddYears(1));
                }
            }
            catch (Exception e)
            {
                return "Error: Failed to save HOD";
            }
            return "Success";
        }
        //TODO: to be refectored  CreateUserViceDean and CreateUserHOD are the same
        [HttpPost("/api/users/CreateUserViceDean/{subordinateUsername}")]
        public async Task<string> CreateUserViceDean(string subordinateUsername)
        {
            // AssignUserRoles(int userId, List<ReadRoleResource> newRoles, int createdById, DateTime expiryDate)
            _useRepository.Username = subordinateUsername;
            var user = await _useRepository.GetMyProfileDetails();

            var username = await _staffAd.GetStaffUsername(user.ViceDeanStaffNumber);
            try
            {
                _useRepository.Username = username;
                var userExists = await _useRepository.Exists();
                if (userExists)
                {
                    var userex = _useRepository.GetMyProfileDetails().Result;
                    //var viceDeanRole = await _useRepository.AssignUserRole(userex.UserId, "Vice Dean", userex.UserId, DateTime.Now.AddYears(1));//Vice Dean is also be applicant
                    var viceDeanRole = await _useRepository.AssignRole(userex.UserId, "Executive / Vice Dean", userex.UserId, DateTime.Now.AddYears(1));
                    var resl = await _useRepository.AssignRole(userex.UserId, "Applicant", userex.UserId, DateTime.Now.AddYears(1));
                }
                else
                {
                    var userdetails = _staffAd.GetUserOracleProfile(user.ViceDeanStaffNumber, username);

                    var newUser = _mapper.Map<UserStoreUser>(userdetails);
                    var createdUser = await _useRepository.Add(newUser);
                    //var rr = await _useRepository.AssignUserRole(createdUser.UserId, "Vice Dean", createdUser.UserId, DateTime.Now.AddYears(1));//Vice Dean is also be applicant
                    var rr = await _useRepository.AssignRole(createdUser.UserId, "Executive / Vice Dean", createdUser.UserId, DateTime.Now.AddYears(1));
                    var resl = await _useRepository.AssignRole(createdUser.UserId, "Applicant", createdUser.UserId, DateTime.Now.AddYears(1));
                }

            }
            catch (Exception e)
            {
                return "Error: Failed to save HOD";
            }
            return "Success";
        }


        [HttpGet("/api/users/Test")]
        public async Task<IActionResult> Test(string userName)
        {
            _staffAd.Options = _options;

            var staffNumber = await _staffAd.GetStaffNumber(userName);
            if (staffNumber == null)
                throw new NotFoundException("Invalid credentials");

            var oracleProfile = _staffAd.GetUserOracleProfile(staffNumber, userName);
            if (oracleProfile == null)
                throw new NotFoundException("User Not found on Oracle");

            var results = _mapper.Map<ReadUserViewModelResource>(oracleProfile);

            return Ok(results);
        }

        [HttpGet("/api/users/GetStaffByIdNumber/{IdNumber}")]
        public async Task<IActionResult> GetStaffByIdNumber(string IdNumber)
        {
            _staffAd.Options = _options;
            ReadUserViewModelResource employee = _staffAd.GetEmployeeInfoByIdNumber(IdNumber);
            employee.Username = await _staffAd.GetStaffUsername(employee.StaffNumber);

            ReadUserViewModelResource results = new ReadUserViewModelResource();

            if (employee.StaffNumber != null)
            {
                results = _mapper.Map<ReadUserViewModelResource>(employee);
            }

            return Ok(results);
        }
        [HttpPost("/api/users/CreateUser")]
        public async Task<IActionResult> Create(NewUserResource model)
        {
            // _staffAd.Options = _options;
            _useRepository.Username = model.Username;
            // _staffAd.Environment = _config.GetSection("AppSettings:Environment").Value;
            try
            {
                var userExists = await _useRepository.Exists();
                if (!userExists)
                {
                    var staffNumber = await _staffAd.GetStaffNumber(model.Username);

                    if (staffNumber == null)
                        return BadRequest("Error: Invalid Credentials");


                    var userdetails = _staffAd.GetUserOracleProfile(staffNumber, model.Username);
                    var newUser = _mapper.Map<UserStoreUser>(userdetails);
                    var createdUser = await _useRepository.Add(newUser);
                }
                var user = _useRepository.GetMyProfileDetails().Result;
                //var rr = await _useRepository.AssignUserRole(createdUser.UserId, "Applicant", createdUser.UserId, DateTime.Now.AddYears(1));
                var rr = await _useRepository.AssignUserRoles(user.UserId, model.Roles, user.UserId, model.ExpiryDate);

                var newCretedUser = await _useRepository.GetMyProfileDetails();
                if (newCretedUser != null)
                    return Ok("Saved Successfully");
            }
            catch (Exception e)
            {
                return BadRequest(e.Message);
            }


            return BadRequest("Internal server error");
        }

        [HttpPost("/api/users/Verify/{username}")]
        public async Task<IActionResult> Verify(string username)
        {
            _staffAd.Options = _options;
            VerifyUserResource verifiedUser = new VerifyUserResource();

            var staffNumber = await _staffAd.GetStaffNumber(username);
            if (staffNumber == null)
            {
                verifiedUser.Message = "User Not Found";
                return Ok(verifiedUser);
            }

            if (staffNumber.Contains("ERROR"))
            {
                verifiedUser.Message = "User Not Found";
                return Ok(verifiedUser);
            }

            var oracleProfile = _staffAd.GetUserOracleProfile(staffNumber, username);
            //if (oracleProfile == null)
            //    throw new NotFoundException("User Not found on Oracle");



            if (oracleProfile != null)
            {
                //TODO auto map this
                verifiedUser.FullNames = oracleProfile.Title + " " + oracleProfile.FirstName + " " + oracleProfile.Surname;
                verifiedUser.Departmnet = oracleProfile.Department;
                verifiedUser.Position = oracleProfile.Position;
                verifiedUser.StaffNumber = oracleProfile.StaffNumber;
                verifiedUser.Faculty = oracleProfile.Faculty;
            }

            return Ok(verifiedUser);
        }
        [HttpPost("/api/users/Dashboad")]
        public async Task<IActionResult> Dashboad(UserParams userparams)
        {
            var results = await _useRepository.AllUsers(userparams);
            return Ok(results);
        }

        [HttpPost("/api/users/AssignRole")]
        public async Task<IActionResult> AssignRole(AssignUserRoleResouce model)
        {
            var results = "";
            try
            {


                _useRepository.Username = model.Username;

                var userExists = await _useRepository.Exists();

                if (userExists)
                {


                    var user = await _useRepository.GetMyProfileDetails();

                    var userRole = await _useRepository.AssignUserRole(user.UserId, model.Role, model.LoggedInUser, model.ExpiryDate);
                    var approver = await _useRepository.AssignTemporaryApprover(user.UserId, model.Role, model.RefNumber, model.TempRole);
                    if (approver != string.Empty)
                    {
                        return BadRequest(approver);
                    }
                }
                else
                {


                    string staffNumber = await _staffAd.GetStaffNumber(model.Username);

                    ReadUserViewModelResource userdetails = _staffAd.GetUserOracleProfile(staffNumber, model.Username);

                    if (userdetails != null)
                    {
                        var newUser = _mapper.Map<UserStoreUser>(userdetails);
                        var createdUser = await _useRepository.Add(newUser);
                        var rr = await _useRepository.AssignUserRole(createdUser.UserId, model.Role, model.LoggedInUser, DateTime.Now.AddYears(1));
                        var newCretedUser = await _useRepository.GetMyProfileDetails();

                        if (newCretedUser != null)
                        {
                            return Ok(newCretedUser);
                        }
                        else
                        {
                            return BadRequest("Invalid User");
                        }

                    }
                    else
                    {
                        return BadRequest("Invalid User");
                    }
                }

            }
            catch (Exception e)
            {
                return BadRequest("Error: Failed to assign role");
            }

            return Ok(results);
        }

        [HttpGet("/api/users/AssignedReferences/{username}")]
        public async Task<IActionResult> AssignedReferences(string username)
        {
            var result = await _useRepository.GetUserTempApprovals(username);

            return Ok(result);
        }

        [HttpPost("/api/users/DeActivateUser/{username}")]
        public async Task<IActionResult> DeActivateUser(string username)
        {
            var results = "";
            try
            {
                _useRepository.Username = username;
                results = await _useRepository.DeActivateUser();
            }
            catch (Exception e)
            {
                return BadRequest("Error: Fialed to assign role");
            }

            return Ok(results);
        }
        [HttpPost("/api/users/ActivateUser/{username}")]
        public async Task<IActionResult> ActivateUser(string username)
        {

            var results = "";
            try
            {
                _useRepository.Username = username;
                results = await _useRepository.ActivateUser();
            }
            catch (Exception e)
            {
                return BadRequest("Error: Fialed to assign role");
            }

            return Ok(results);
        }
    }
}