using AutoMapper;
using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;
using System.Threading.Tasks;
using UCDG.Application.Interface;
using UCDG.Domain.Entities;
using UDCG.Application.Feature.Application;
using UDCG.Application.Feature.Application.Interface;
using UDCG.Application.Feature.Application.Resources;
using UDCG.Application.Feature.ProgressReport;
using UDCG.Application.Feature.ProgressReport.Interface;
using UDCG.Application.Interface;

namespace UCDGAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class DocumentsController : ControllerBase
    {
        private readonly IDocumentRepository _documentRepository;
        private readonly IProgressReportRepository _progressReportRepository;
        private readonly IMapper _mapper;

        public DocumentsController(IDocumentRepository documentRepository, IMapper mapper, IProgressReportRepository progressReportRepository)
        {
            _documentRepository       = documentRepository;
            _mapper                   = mapper;
            _progressReportRepository = progressReportRepository;
        }

        [HttpPost]
        public async Task<ActionResult<List<UploadDocumentViewModel>>> PostDocuments(List<UploadDocumentViewModel> uploadDocuments)
        {
            List<UploadDocumentViewModel> doclist = new List<UploadDocumentViewModel>();

            if (uploadDocuments.Count > 0)
            {
                doclist = await _documentRepository.Add(uploadDocuments);
            }

            return doclist;

        }

        [HttpPost("PostDocumentsV2")]
        public async Task<ActionResult<List<UploadDocumentViewModel>>> PostDocumentsV2(List<UploadDocumentViewModel> uploadDocuments)
        {
            List<UploadDocumentViewModel> doclist = new List<UploadDocumentViewModel>();

            if (uploadDocuments.Count > 0)
            {
                doclist = await _documentRepository.AddV2(uploadDocuments);
            }

            return doclist;

        }

        [HttpPost("CreateMotivationalLetterDoc")]
        public async Task<ActionResult<List<MotivationLetterReadModel>>> CreateMotivationalLetterDoc(List<MotivationLetterReadModel> uploadDocuments)
        {
            List<MotivationLetterReadModel> doclist = new List<MotivationLetterReadModel>();

            if (uploadDocuments.Count > 0)
            {
                doclist = await _documentRepository.CreateMotivationalLetterDoc(uploadDocuments);
            }

            return doclist;

        }

        [HttpGet("{applicationsId}")]
        public async Task<ActionResult<List<UploadDocumentViewModel>>> GetDocuments(int applicationsId)
        {
            List<UploadDocumentViewModel> doclist = new List<UploadDocumentViewModel>();
            if (applicationsId != 0)
            {
                doclist = await _documentRepository.GetDocumentsByApplicationId(applicationsId);
            }

            return doclist;

        }


        [HttpGet("GetDocumentsListByApplicationsId/{applicationsId}")]
        public async Task<ActionResult<List<ReadDocumentResource>>> GetDocumentsListByApplicationsId(int applicationsId)
        {

            try
            {

                var results = await _documentRepository.GetDocumentsListByApplicationsId(applicationsId);
                var docList = _mapper.Map<List<ReadDocumentResource>>(results);
                return docList;
            }
            catch (System.Exception e)
            {

                return BadRequest();
            }

        }
        [HttpGet("GetDocument/{documentId}")]
        public  ActionResult<byte[]> GetDocument(int documentId)
        {
            var results =  _documentRepository.GetDocumentById(documentId);
            //var results = _documentRepository.GetDocumentById(3244);

            return results;
        }

        [HttpGet("DeleteDocument/{documentId}")]
        public async Task<ActionResult<List<UploadDocumentViewModel>>> DeleteDocument(int documentId)
        {
            List<UploadDocumentViewModel> doclist = new List<UploadDocumentViewModel>();

            doclist = await _documentRepository.DeleteDocumentById(documentId);
            return doclist;
        }


        [HttpPost("UploadProgressReportDocuments")]
        public async Task<ActionResult<List<CreateDocumentViewModel>>> UploadProgressReportDocuments(List<CreateDocumentViewModel> uploadDocuments)
        {
            List<CreateDocumentViewModel> doclist = new List<CreateDocumentViewModel>();

            if (uploadDocuments.Count > 0)
            {
                doclist = await _progressReportRepository.DocumentUpload(uploadDocuments);
            }

            return doclist;

        }

        [HttpPost("UploadProgressReportDocumentsV2")]
        public async Task<ActionResult<List<CreateDocumentViewModel>>> UploadProgressReportDocumentsV2(List<CreateDocumentViewModel> uploadDocuments)
        {
            List<CreateDocumentViewModel> doclist = new List<CreateDocumentViewModel>();

            if (uploadDocuments.Count > 0)
            {
                doclist = await _progressReportRepository.DocumentUploadV2(uploadDocuments);
            }

            return doclist;

        }

        [HttpGet("GetProgressReportDocuments/{applicationsId}")]
        public async Task<ActionResult<List<CreateDocumentViewModel>>> GetProgressReportDocuments(int applicationsId)
        {
            List<CreateDocumentViewModel> doclist = new List<CreateDocumentViewModel>();
            if (applicationsId != 0)
            {
                doclist = await _progressReportRepository.GetPrgressReportDocumentsByApplicationId(applicationsId);
            }

            return doclist;

        }

        [HttpGet("GetProgressReportDocument/{documentId}")]
        public ActionResult<byte[]> GetProgressReportDocument(int documentId)
        {
            var results = _progressReportRepository.GetProgressReportDocument(documentId);
            return results;
        }

        [HttpGet("GetProgressReportDocumentV2/{documentId}")]
        public async Task<ActionResult<byte[]>> GetProgressReportDocumentV2(int documentId)
        {
            var results = await _progressReportRepository.GetProgressReportDocumentV2(documentId);
            return results;
        }

        [HttpGet("DeleteProgressReportDocument/{documentId}")]
        public async Task<ActionResult<List<CreateDocumentViewModel>>> DeleteProgressReportDocument(int documentId)
        {
            List<CreateDocumentViewModel> doclist = new List<CreateDocumentViewModel>();

            doclist = await _progressReportRepository.DeleteProgressReportDocument(documentId);
            return doclist;
        }

        [HttpGet("GetDocumentV2/{documentId}")]
        public async Task<ActionResult<byte[]>> GetDocumentV2(int documentId)
        {
            var results = await _documentRepository.GetDocumentByIdV2(documentId);
            return results;
        }

    }
}
