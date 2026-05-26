using AutoMapper;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UCDG.Domain.Entities;
using UDCG.Application.Feature.Application.Resources;
using UDCG.Application.Feature.ProgressReport;
using UDCG.Application.Feature.ProgressReport.Interface;

namespace UCDGAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ProgressReportController : ControllerBase 
    {
        private readonly IProgressReportRepository _progressReportRepository; 
        private readonly IMapper _mapper;
        public ProgressReportController(IProgressReportRepository progressReportRepository, IMapper mapper)
        {
            _progressReportRepository = progressReportRepository; 
            _mapper = mapper;
        }



        [HttpPost("AddProgressReport")]
        public async Task<ActionResult<ProgressReportDetailsViewModel>> PostProgressReport(ProgressReportDetailsViewModel application)
        {
            try
            {
                var viewModel = new ProgressReportDetailsViewModel();
                

                viewModel = await _progressReportRepository.GetProgressReportByApplicationId(application.ApplicationId);

                if (viewModel == null)
                {
                    var result = new ProgressReports();

                    result = await _progressReportRepository.Add(application);

                    viewModel = new ProgressReportDetailsViewModel();

                    viewModel.Id                                   = result.Id;
                    viewModel.ApplicationId                        = result.Application.Id;
                    viewModel.ReferenceNumber                      = result.Application.ReferenceNumber;
                    viewModel.ProgressReportStatusId               = result.ProgressReportStatus.ProgressReportStatusId;
                    viewModel.Status                               = result.ProgressReportStatus.Status;
                    viewModel.IsComplete                           = result.IsComplete;
                    viewModel.CreatedDate                          = result.CreatedDate;
                    viewModel.IsQualificationInPrgress             = result.IsQualificationInPrgress;
                    viewModel.QualificationName                    = result.QualificationName;
                    viewModel.QualificationInPrgressFieldOfStudy   = result.QualificationInPrgressFieldOfStudy;
                    viewModel.QualificationInPrgressTitleofThesis  = result.QualificationInPrgressTitleofThesis;
                    viewModel.QualificationInPrgressInstitution    = result.QualificationInPrgressInstitution;
                    viewModel.QualificationInPrgressGraduationYear = result.QualificationInPrgressGraduationYear;
                    viewModel.IsQualificationGraduated             = result.IsQualificationGraduated;
                    viewModel.QualificationGraduatedName           = result.QualificationGraduatedName;
                    viewModel.QualificationGraduatedFieldOfStudy   = result.QualificationGraduatedFieldOfStudy;
                    viewModel.QualificationGraduatedTitleofThesis  = result.QualificationGraduatedTitleofThesis;
                    viewModel.QualificationGraduatedInstitution    = result.QualificationGraduatedInstitution;
                    viewModel.QualificationGraduatedYear           = result.QualificationGraduatedYear;
                    viewModel.IsReliefAppointment                  = result.IsReliefAppointment;
                    viewModel.IsResearchPublication                = result.IsResearchPublication;
                    viewModel.ResearchAccreditedJournal            = result.ResearchAccreditedJournal;
                    viewModel.ResearchAccreditedChapter            = result.ResearchAccreditedChapter;
                    viewModel.ResearchAccreditedBook               = result.ResearchAccreditedBook;
                    viewModel.ResearchAccreditedConference         = result.ResearchAccreditedConference;
                    viewModel.IsResearchProject                    = result.IsResearchProject;
                    viewModel.ResearchProjectSupport               = result.ResearchProjectSupport;
                    viewModel.Activities                           = result.Activities;
                    viewModel.Outputs                              = result.Outputs;
                    viewModel.Outcome                              = result.Outcome;
                    viewModel.IsCollaborativeProject               = result.IsCollaborativeProject;
                    viewModel.CollaborativeProjectSupported        = result.CollaborativeProjectSupported;
                    viewModel.CollaborativeActivities              = result.CollaborativeActivities;
                    viewModel.CollaborativeOutputs                 = result.CollaborativeOutputs;
                    viewModel.CollaborativeOutcome                 = result.CollaborativeOutcome;
                }


                return viewModel;
            }
            catch(Exception msg)
            {
                return null;
            }
        }


        [HttpPost("AddProgressReportV2")]
        public async Task<ActionResult<ProgressReportDetailsViewModel>> PostProgressReportV2(ProgressReportDetailsViewModel application)
        {
            try
            {
                var viewModel = new ProgressReportDetailsViewModel();


                viewModel = await _progressReportRepository.GetProgressReportByApplicationId(application.ApplicationId);

                if (viewModel == null)
                {
                    var result = new ProgressReports();

                    result = await _progressReportRepository.Add(application);

                    viewModel = await _progressReportRepository.GetProgressReportByApplicationId(result.ApplicationId);
                }

                return viewModel;
            }
            catch (Exception msg)
            {
                return null;
            }
        }

        [HttpPost("UpdateProgressReport")]
        public async Task<ActionResult<ProgressReportDetailsViewModel>> UpdateProgressReport(ProgressReportDetailsViewModel application)
        {
            try
            {
                var viewModel = new ProgressReportDetailsViewModel();

                var result = await _progressReportRepository.Update(application);
                  
                viewModel.Id = result.Id;   

                return viewModel;
            }
            catch (Exception msg)
            {
                return null;
            }
        }

        [HttpGet("GetCommentsByReportId/{reportId}")]
        public async Task<List<ProgressReportCommentsViewModel>> GetCommentsByReportId(int reportId)
        {
            try
            {
                var results = await _progressReportRepository.GetCommentsByReportId(reportId);
                

                var commentsViewModel = new List<ProgressReportCommentsViewModel>();

                foreach(var item in results)
                {
                    ProgressReportCommentsViewModel model = new ProgressReportCommentsViewModel();

                    model.Comment          = item.Comment;
                    model.UserId           = item.UserId != null ? (int)item.UserId : (int)item.UserStoreUserId;
                    model.AddedBy          = item.DisplayName;
                    model.ProgressReportId = item.ProgressReports.Id;

                    commentsViewModel.Add(model);
                }
             
                return commentsViewModel;
            }
            catch (Exception Msg)
            {
                return null;
            }
        }

        [HttpGet("GetCommentsListByApplicationsId/{applicationsId}")]
        public async Task<List<ProgressReportCommentsViewModel>> GetCommentsListByApplicationsId(int applicationsId)
        {

            try
            {
                var results = await _progressReportRepository.GetCommentsListByApplicationsId(applicationsId);


                var commentsViewModel = new List<ProgressReportCommentsViewModel>();

                foreach (var item in results)
                {
                    ProgressReportCommentsViewModel model = new ProgressReportCommentsViewModel();

                    model.Comment = item.Comment;
                    model.UserId = item.User.UserId;
                    model.AddedBy = item.User.FirstName + " " + item.User.Surname;
                    model.ProgressReportId = item.ProgressReports.Id;

                    commentsViewModel.Add(model);
                }

                return commentsViewModel;
            }
            catch (Exception Msg)
            {
                return null;
            }
        }


        [HttpPost("FinalizeProgressReport")]
        public async Task<ActionResult<ProgressReportDetailsViewModel>> FinalizeProgressReport(ProgressReportDetailsViewModel application)
        {
            try
            {
                var viewModel = new ProgressReportDetailsViewModel();

                var result = await _progressReportRepository.FinalizeProgressReport(application);
                  
                viewModel.Id = result.Id;

                return viewModel;
            }
            catch (Exception msg)
            {
                return null;
            }
        }

        [HttpPost("RFIProgressReport")]
        public async Task<ActionResult<ProgressReportDetailsViewModel>> RFIProgressReport(ProgressReportDetailsViewModel application)
        {
            try
            {
                var viewModel = new ProgressReportDetailsViewModel();

                var result = await _progressReportRepository.RFIProgressReport(application);

                viewModel.Id = result.Id;

                return viewModel;
            }
            catch (Exception msg)
            {
                return null;
            }
        }

        [HttpGet("ViewProgressReport/{applicationId}")]
        public async Task<ActionResult<ProgressReportDetailsViewModel>> ViewProgressReport(int applicationId)
        {
            try
            {
                var viewModel = new ProgressReportDetailsViewModel();

                viewModel = await _progressReportRepository.GetCompletedProgressReportByApplicationId(applicationId);
                 
                return viewModel;
            }
            catch (Exception msg)
            {
                return null;
            }
        }

        [HttpGet("DownloadCompleteProgressReport/{reportId}")]
        public async Task<ActionResult<ProgressReportDetailsViewModel>> DownloadCompleteProgressReport(int reportId)
        {

            try
            {
                var viewModel = new ProgressReportDetailsViewModel();

                viewModel = await _progressReportRepository.DownloadCompleteProgressReport(reportId);

                return viewModel;
            }
            catch (Exception msg)
            {
                return null;
            }
        }

        [HttpGet("GetProgressReportDetails/{applicationId}")]
        public async Task<ActionResult<ProgressReportDetailsViewModel>> GetProgressReportDetails(int applicationId)
        {
            try
            {
                var viewModel = await _progressReportRepository.GetProgressReportByApplicationId(applicationId);

                return viewModel;
            }
            catch (Exception msg)
            {
                return null;
            }
        }

        [HttpGet("GetProgressReportSubmitted")]
        public async Task<List<ProgressReportDetailsViewModel>> GetProgressReportSubmitted()
        {
            var applications = new List<ProgressReportDetailsViewModel>();

            try
            {
                var results = await _progressReportRepository.GetProgressReportSubmitted();
                return results;
          
            }
            catch (Exception Msg)
            {
                return null;
            }

            
        }

        [HttpGet("GetProgressReportPending")]
        public async Task<List<ReadApplicationResource>> GetProgressReportPending()
        {
            List<ReadApplicationResource> applications;

            try
            {
                var results = await _progressReportRepository.GetProgressReportPending();
                applications = _mapper.Map<List<ReadApplicationResource>>(results);
            }
            catch (Exception Msg)
            {
                return null;
            }

            return applications;
        }

        [HttpPost("AddComments")]
        public async Task<ActionResult<ProgressReportCommentsViewModel>> AddComments(ProgressReportCommentsViewModel model)
        {
            ProgressReportComments progressReports = await _progressReportRepository.AddComments(model);

            ProgressReportCommentsViewModel commentsViewModel = new ProgressReportCommentsViewModel();

            commentsViewModel.ProgressReportId = progressReports.ProgressReports.Id;
            commentsViewModel.Comment = progressReports.Comment;
            commentsViewModel.UserId = progressReports.User.UserId; 

            return commentsViewModel;
        }

        [HttpPost("AddCommentsV2")]
        public async Task<ActionResult<ProgressReportCommentsViewModel>> AddCommentsV2(ProgressReportCommentsViewModel model)
        {
            ProgressReportComments progressReports = await _progressReportRepository.AddCommentsV2(model);

            ProgressReportCommentsViewModel commentsViewModel = new ProgressReportCommentsViewModel();

            commentsViewModel.ProgressReportId = progressReports.ProgressReports.Id;
            commentsViewModel.Comment = progressReports.Comment;
            commentsViewModel.UserId = model.UserId;

            return commentsViewModel;
        }
    }
}
