using FMS.Domain.Dto;
using FMS.Domain.Repositories;
using FMS.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FMS.Pages.Reporting.SiteSummary
{
    [AllowAnonymous]
    public class ReportModel : PageModel
    {
        private readonly IReportingRepository _repository;
        private readonly IConfiguration _configuration;
        private readonly ILocationRepository _locationRepository;

        public ReportModel(IReportingRepository repository,
                           IConfiguration configuration,
                           ILocationRepository locationRepository)
        {
            _repository = repository;
            _configuration = configuration;
            _locationRepository = locationRepository;
        }

        [BindProperty]
        public SiteSummaryQuerySpec Spec { get; set; }

        public bool ShowHeader { get; set; } = false;

        [BindProperty]
        public IReadOnlyList<SiteSummaryReportDto> ReportList { get; set; } = [];

        [BindProperty]
        public SiteSummaryReportDto Report { get; set; }

        public async Task<IActionResult> OnGetAsync(SiteSummaryQuerySpec spec = null, [FromRoute] string hsiId = null)
        {
            if (!string.IsNullOrEmpty(hsiId))
            {
                Report = await _repository.GetSingleFacilitySiteSummaryDtoAsync(hsiId);
                if (Report == null) 
                    {
                        return NotFound();
                    }
                ReportList = [Report];
                ShowHeader = false;
                return Page();
            }

            if (User.Identity is not { IsAuthenticated: true })
                return Challenge();

            Spec = spec;
            Spec.TrimAll();
            ShowHeader = Spec.ShowHeader;

            ReportList = await _repository.GetFacilitySiteSummaryDtoAsync(Spec);

            return Page();
        }

        public async Task<IActionResult> OnGetMapImageAsync(string hsiId)
        {
            Response.Headers.CacheControl = "no-store, no-cache, must-revalidate, max-age=0";
            Response.Headers.Pragma = "no-cache";
            Response.Headers.Expires = "0";
            
            bool edited = false;
            var facility = await _repository.GetSingleFacilitySiteSummaryDtoAsync(hsiId);
            if (facility.LocationDetails == null)
            {
                edited = true;
                Domain.Entities.Location location = new(facility.Id);
                facility.LocationDetails = location;
            }

            var imageFile = await GetMapImagePath(facility, edited);

            if (!string.IsNullOrWhiteSpace(imageFile))
            {
                return PhysicalFile(imageFile, "image/png");
            }
            return null;
        }
          
        public async Task<string> GetMapImagePath(SiteSummaryReportDto facility,bool edited)
        {
            bool updateMapProperties = false;
            if (facility.LocationDetails.MapType == null)
            {
                facility.LocationDetails.MapType = "roadmap";
                updateMapProperties = true;
                edited = true;
            }

            if (facility.LocationDetails.MapZoom == null)
            {
                facility.LocationDetails.MapZoom = "15";
                updateMapProperties = true;
                edited = true;
            }

            var MapProps = new MapProperties(facility.LocationDetails.Id, facility.FacilityNumber, facility.Latitude, facility.Longitude, facility.LocationDetails.MapZoom, facility.LocationDetails.MapType, edited, updateMapProperties);

            return await new MapHelper(_configuration, _locationRepository).GetMapImage(MapProps);
        }

        public string GetStatusLanguage(SiteSummaryReportDto facility) =>
            SiteSummaryHelper.GetCleanupStatusLanguage(facility);

        public string GetScoreLanguage(SiteSummaryReportDto facility)
        {
            var groundWaterLang = SiteSummaryHelper.GetLanguageForGWScore(facility);
            var onsiteScoreLang = SiteSummaryHelper.GetLanguageForOSScore(facility);
            var exLang = "";
            if (facility.ScoreDetails != null && facility.ScoreDetails.UseComments)
            {
                exLang = SiteSummaryHelper.GetLanguageForExceptions(facility);
            }

            return groundWaterLang + onsiteScoreLang + exLang;
        }

        public bool HasSublistedParcels(SiteSummaryReportDto facility)
        {
            foreach (var parcel in facility.Parcels)
            {
                if (parcel.ParcelType?.Name == "SubList")
                {
                    return true;
                }
            }
            return false;
        }
    }
}
