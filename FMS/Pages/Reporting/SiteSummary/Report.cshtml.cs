using DocumentFormat.OpenXml.Office2010.Excel;
using DocumentFormat.OpenXml.Vml;
using FMS.Domain.Dto;
using FMS.Domain.Repositories;
using FMS.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using NUglify.Helpers;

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

        //public string GoogleMapsApiKey => _configuration["GoogleMapSettings:ApiKey"] ?? string.Empty;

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

        //public string GetGoogleMapsUrl(SiteSummaryReportDto facility)
        //{
        //    if (facility.Latitude != 0 && facility.Longitude != 0 && facility.LocationDetails != null)
        //    {
        //        return
        //            $"https://maps.googleapis.com/maps/api/staticmap?center={facility.Latitude},{facility.Longitude}&zoom={facility.LocationDetails?.MapZoom}&size=250x250&markers=color:red|{facility.Latitude},{facility.Longitude}&maptype=roadmap&key={GoogleMapsApiKey}&style=feature:poi|visibility:off";
        //    }
        //    return null;
        //}

        //public async Task<IActionResult> OnGetImageAsync(string hsiId)
        //{
        //    Response.Headers.CacheControl = "no-store, no-cache, must-revalidate, max-age=0";
        //    Response.Headers.Pragma = "no-cache";
        //    Response.Headers.Expires = "0";

        //    Report = await _repository.GetSingleFacilitySiteSummaryDtoAsync(hsiId);
        //    var imageFile = await GetMapImage(Report);

        //    if (!string.IsNullOrWhiteSpace(imageFile))
        //    {
        //        return PhysicalFile(imageFile, "image/png");
        //    }
        //    return null;
        //}

        public async Task<IActionResult> OnGetMapImageAsync(string hsiId)
        {
            Response.Headers.CacheControl = "no-store, no-cache, must-revalidate, max-age=0";
            Response.Headers.Pragma = "no-cache";
            Response.Headers.Expires = "0";

            var facility = await _repository.GetSingleFacilitySiteSummaryDtoAsync(hsiId);
            var imageFile = await GetMapImagePath(facility);

            if (!string.IsNullOrWhiteSpace(imageFile))
            {
                return PhysicalFile(imageFile, "image/png");
            }
            return null;
        }
          
        public async Task<string> GetMapImagePath(SiteSummaryReportDto facility)
        {
            bool updateMapProperties = false;
            if (facility.LocationDetails.MapType == null || facility.LocationDetails.MapZoom == null)
            {
                updateMapProperties = true;
            }

            var MapProps = new MapProperties(facility.LocationDetails.Id, facility.FacilityNumber, facility.Latitude, facility.Longitude, facility.LocationDetails.MapZoom, facility.LocationDetails.MapType, false, updateMapProperties);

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
