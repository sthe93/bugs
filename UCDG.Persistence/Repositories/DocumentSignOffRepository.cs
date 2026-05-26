using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
//look at the role interface 

using UCDG.Domain.Entities;
using UCDG.Persistence.Enums;
using UDCG.Application.Common.Constants;
using UDCG.Application.Feature.Application.Interface;
using UDCG.Application.Feature.DocumentSignOff.Resources;
using UDCG.Application.Feature.Roles.Resources;

namespace UCDG.Persistence.Repositories
{
    public class DocumentSignOffRepository : IDocumentSignOffRepository
    {
        private readonly UCDGDbContext _context;
        private readonly UserStoreDbContext _userStoreDbContext;

        public DocumentSignOffRepository(UCDGDbContext context, UserStoreDbContext userStoreDbContext)
        {
            _context = context;
            _userStoreDbContext = userStoreDbContext;
        }

        public async Task<DocumentSignOffs> AddDocumentSignOff(ReadDocumentSignOffViewModel model)
        {
            try
            {
                DocumentSignOffs docs = await _context.DocumentSignOffs.FirstOrDefaultAsync(u => u.ReferenceNumber == model.ReferenceNumber);
                if (docs == null)
                {

                    DocumentSignOffs documenSignOffs = new DocumentSignOffs();
                    documenSignOffs.DocumentType = model.DocumentType;
                    documenSignOffs.UserId = model.UserId;
                    documenSignOffs.UserStoreUserId = model.UserId;
                    documenSignOffs.UserFullName = model.UserFullName;
                    documenSignOffs.SignedDate = model.SignedDate;
                    documenSignOffs.UserRoleName = model.UserRoleName;
                    documenSignOffs.ReferenceNumber = model.ReferenceNumber;
                    documenSignOffs.ApplicationsId = model.ApplicationsId;


                    var results = await _context.DocumentSignOffs.AddAsync(documenSignOffs);
                    await _context.SaveChangesAsync();

                    return documenSignOffs;
                }
                return null;
            }
            catch (Exception Msg)
            {
                throw new NotImplementedException(Msg.ToString());
            }
        }

        ////this works 
        public async Task<List<Applications>> GetMyApplicationsByReff2(string reff)
        {
            var res = await _context.Applications
                .Include(o => o.ApplicationStatus)
                .Include(o => o.Applicant)
                .Include(o => o.FundingCalls)

               .Where(o => o.ReferenceNumber == reff && o.ApplicationStatus.Status.ToLower().Trim() == ApplicationStatusEnum.Approved.GetDescription().ToLower().Trim()).ToListAsync();
            return res;

            //  Applications application = await _context.Applications.Include(c => c.User).Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).FirstOrDefaultAsync(f => f.Id == id );
        }
        //  get applications by ID
        public async Task<(Applications, UserStoreUser)> GetMyApplicationsByReff(string reff)
        {
            try
            {
                if (reff != null)
                {
                    Applications application = await _context.Applications.Include(c => c.Applicant).Include(c => c.FundingCalls).Include(c => c.ApplicationStatus).FirstOrDefaultAsync(f => f.ReferenceNumber == reff);

                    var applicantIgnored = application.Applicant;

                    if (applicantIgnored != null && _context.Entry(applicantIgnored).State != EntityState.Detached)
                    {
                        _context.Entry(applicantIgnored).State = EntityState.Detached;
                    }

                    if (application.ApplicantUserStoreUserId != null)
                    {
                        var applicant = _userStoreDbContext.Users.Where(u => u.UserId == (int)application.ApplicantUserStoreUserId).FirstOrDefault();

                        if (applicant == null)
                        {
                            applicantIgnored = _context.Users.Where(u => u.UserId == application.UserId).FirstOrDefault();
                            application.Applicant = applicantIgnored;
                        }
                        else
                        {
                            applicantIgnored = new User
                            {
                                FirstName = applicant.Name,
                                Surname = applicant.Surname,
                                Nationality = applicant.Nationality,
                                IdPassportNumber = applicant.IdNumber,
                                DateOfBirth = (DateTime)applicant.DateOfBirth,
                                EmailAddress = applicant.Email,
                                AlternativeEmailAddress = applicant.AlternativeEmailAddress,
                                CellPhoneNumber = applicant.CellPhone,
                                TelephoneNumber = applicant.OfficeContact,
                                IsProfileCompleted = true, //applicant.IsProfileCompleted,
                                Campus = applicant.Campus,
                                Title = applicant.Title,
                                StaffNumber = applicant.HRPostNumber,
                                Position = applicant.Position,
                                IsAcademic = true,//applicant.IsAcademic,
                                Gender = applicant.Gender,
                                Department = applicant.Department,
                                Race = applicant.Race,
                                Faculty = applicant.FacultyDivision,
                                HOD = applicant.LineManagerName,
                                HODStaffNUmber = applicant.LineManagerStaffNumber,
                                UserId = applicant.UserId,
                                Username = applicant.Username,
                                OtherProgramme = false,// applicant.OtherProgramme,
                                OtherProgrammeName = "N/A",// applicant.OtherProgrammeName,
                                OtherFundSource = false,//applicant.OtherFundSource,
                                OtherFundSourceName = "N/A",//applicant.OtherFundSourceName,
                                ViceDean = applicant.ViceDean,
                                ViceDeanStaffNUmber = applicant.ViceDeanStaffNumber,
                                UserRoles = applicant.UserRoles
                            };
                            application.Applicant = applicantIgnored;
                        }
                    }

                    if (application.ApplicationStatus.ApplicationStatusId == (int)ApplicationStatusEnum.ApprovedbySIADirector)
                    {
                        var siaUser = await (from user in _userStoreDbContext.Users
                                             join userrole in _userStoreDbContext.UserRoles.Where(a => a.RoleId == (int)RolesEnum.SIA_Director && a.IsActive == true)
                                             on user.UserId equals userrole.UserId
                                             select new
                                             {
                                                 user.Surname,
                                                 user.Title,
                                                 user.Name
                                             }).FirstOrDefaultAsync();
                        return (application, new UserStoreUser() { Surname = siaUser.Surname, Name = siaUser.Name });
                    }
                    return (application, null);

                }
                return (null, null);

            }
            catch (Exception Msg)
            {
                throw new NotImplementedException(Msg.ToString());
            }
        }

        public async Task<DocumentSignOffs> GetAppliocationWithSignature(string reff, int Id, string Role, int UserId)
        {
            if (reff != null && Id > 0 && Role != null && UserId > 0)
            {
                DocumentSignOffs sing = await _context.DocumentSignOffs
                     .FirstOrDefaultAsync(u => u.UserId == UserId && u.ReferenceNumber == reff && u.ApplicationsId == Id);

                return sing;

            }
            return null;
        }

        public bool IsSigned(string refferenceNumber, int applicationId, int userId)
        {

            DocumentSignOffs sign = _context.DocumentSignOffs
           .FirstOrDefault(u => u.UserId == userId && u.ReferenceNumber == refferenceNumber && u.ApplicationsId == applicationId);

            return sign != null;

        }


        public async Task<DocumentSignOffs> GetConfirmationSignature(string reff, string Role, int UserId, int Id)
        {
            try
            {
                if (reff != null && UserId > 0 && Role != null && Id > 0)
                {
                    DocumentSignOffs application = await _context.DocumentSignOffs
                        .Include(c => c.Applications)
                       .FirstOrDefaultAsync(c => c.ReferenceNumber == reff && c.UserId == UserId && c.UserRoleName == Role && c.ApplicationsId == Id);

                    return application;
                }
                return null;

            }
            catch (Exception Msg)
            {
                throw new NotImplementedException(Msg.ToString());
            }
        }


        //still Need to debug here 
        public async Task<UserStoreUser> GetSiadirectorsDetails()
        {
            try
            {

                UserStoreUser user = await _userStoreDbContext.Users.Include(r => r.UserRoles).FirstOrDefaultAsync(r => r.Username == UserRolesConstants.SIADirector);
                return user;

            }
            catch (Exception Msg)
            {
                throw new NotImplementedException(Msg.ToString());
            }


        }



    }
}



