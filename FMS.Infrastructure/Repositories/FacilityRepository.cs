using Dapper;
using FMS.Domain.Data;
using FMS.Domain.Dto;
using FMS.Domain.Dto.PaginatedList;
using FMS.Domain.Entities;
using FMS.Domain.Repositories;
using FMS.Domain.Utils;
using FMS.Infrastructure.Contexts;
using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace FMS.Infrastructure.Repositories
{
    public class FacilityRepository : IFacilityRepository
    {
        private readonly FmsDbContext _context;
        public FacilityRepository(FmsDbContext context) => _context = context;

        public Task<bool> FacilityExistsAsync(Guid id) =>
            _context.Facilities.AnyAsync(e => e.Id == id);

        public async Task<FacilityDetailDto> GetFacilityForLocationAsync(Guid id)
        {
            var facility = await _context.Facilities.AsNoTracking()
                .Include(e => e.County)
                .Include(e => e.FacilityStatus)
                .Include(e => e.FacilityType)
                .Include(e => e.BudgetCode)
                .Include(e => e.OrganizationalUnit)
                .Include(e => e.ComplianceOfficer)
                .Include(e => e.File)
                .Include(e => e.RetentionRecords)
                .SingleOrDefaultAsync(e => e.Id == id);

            if (facility == null) return null;
            
            facility.LocationDetails = await _context.Locations
                    .AsNoTracking()
                    .Include(e => e.LocationClass)
                    .Where(e => e.FacilityId == id)
                    .FirstOrDefaultAsync();
            facility.LocationDetails ??= new Location(facility.Id);

            var facilityDetail = new FacilityDetailDto(facility);

            return facilityDetail;
        }

        public async Task<FacilityDetailDto> GetFacilityAsync(Guid id)
        {
            var facility = await _context.Facilities.AsNoTracking()
                .Include(e => e.County)
                .Include(e => e.FacilityStatus)
                .Include(e => e.FacilityType)
                .Include(e => e.BudgetCode)
                .Include(e => e.OrganizationalUnit)
                .Include(e => e.ComplianceOfficer)
                .Include(e => e.File)
                .Include(e => e.RetentionRecords)
                .SingleOrDefaultAsync(e => e.Id == id);

            if (facility == null) return null;


            facility.RetentionRecords = facility.RetentionRecords
                .OrderBy(e => e.StartYear)
                .ThenBy(e => e.EndYear)
                .ThenBy(e => e.BoxNumber).ToList();

            if (facility.FacilityType.Name == "HSI" || (facility.FacilityType.Name == "VRP" && facility.FacilityStatus.Name == "Event Tracking On"))
            {
                facility.HsrpFacilityProperties = await _context.HsrpFacilityProperties
                    .AsNoTracking()
                    .Include(e => e.OrganizationalUnit)
                    .Include(e => e.ComplianceOfficer)
                    .Where(e => e.FacilityId == id)
                    .FirstOrDefaultAsync();
                facility.HsrpFacilityProperties ??= new HsrpFacilityProperties(facility.Id);

                facility.LocationDetails = await _context.Locations
                    .AsNoTracking()
                    .Include(e => e.LocationClass)
                    .Where(e => e.FacilityId == id)
                    .FirstOrDefaultAsync();
                facility.LocationDetails ??= new Location(facility.Id);
                if (string.IsNullOrEmpty(facility.LocationDetails.MapType))
                {
                    facility.LocationDetails.MapType = "roadmap";
                    await _context.Locations
                        .Where(e => e.FacilityId == id)
                        .ExecuteUpdateAsync(e => e.SetProperty(l => l.MapType, "roadmap"));
                }
                if (string.IsNullOrEmpty(facility.LocationDetails.MapZoom))
                {
                    facility.LocationDetails.MapZoom = "15";
                    await _context.Locations
                        .Where(e => e.FacilityId == id)
                        .ExecuteUpdateAsync(e => e.SetProperty(l => l.MapZoom, "15"));
                }

                facility.Parcels = await _context.Parcels
                    .AsNoTracking()
                    .Where(e => e.FacilityId == id)
                    .Include(e => e.ParcelType)
                    .OrderByDescending(e => e.Active)
                    .ThenBy(e => e.ListDate)
                    .ThenBy(e => e.DeListDate)
                    .ToListAsync();

                facility.Contacts = await _context.Contacts
                    .AsNoTracking()
                    .Where(e => e.FacilityId == id)
                    .Include(e => e.ContactType)
                    .Include(e => e.Phones.OrderByDescending(p => p.Active))
                    .OrderByDescending(e => e.Active)
                    .ThenBy(e => e.FamilyName)
                    .ThenBy(e => e.GivenName)
                    .ToListAsync();

                if (facility.FacilityType.Name == "HSI")
                {
                    facility.ScoreDetails = await _context.Scores
                        .AsNoTracking()
                        .Where(e => e.FacilityId == id)
                        .FirstOrDefaultAsync();
                    if (facility.ScoreDetails == null)
                    {
                        facility.ScoreDetails = new Score(facility.Id);
                        await _context.Scores.AddAsync(facility.ScoreDetails);
                        await _context.SaveChangesAsync();
                    }

                    facility.Substances = await _context.Substances
                        .AsNoTracking()
                        .Include(e => e.Chemical)
                        .Where(e => e.FacilityId == id)
                        .OrderByDescending(e => e.Active)
                        .ThenByDescending(e => e.Chemical.Active)
                        .ThenBy(e => e.Chemical.CommonName)
                        .ToListAsync();

                    facility.GroundwaterScoreDetails = await _context.GroundwaterScores
                        .AsNoTracking()
                        .Where(e => e.FacilityId == id)
                        .Include(e => e.Substance)
                        .Include(e => e.Substance.Chemical)
                        .FirstOrDefaultAsync();
                    if (facility.GroundwaterScoreDetails == null)
                    {
                        facility.GroundwaterScoreDetails = new GroundwaterScore(facility.Id);
                        await _context.GroundwaterScores.AddAsync(facility.GroundwaterScoreDetails);
                        await _context.SaveChangesAsync();
                    }

                    facility.OnsiteScoreDetails = await _context.OnsiteScores
                        .AsNoTracking()
                        .Where(e => e.FacilityId == id)
                        .Include(e => e.Substance)
                        .Include(e => e.Substance.Chemical)
                        .FirstOrDefaultAsync();
                    if (facility.OnsiteScoreDetails == null)
                    {
                        facility.OnsiteScoreDetails = new OnsiteScore(facility.Id);
                        await _context.OnsiteScores.AddAsync(facility.OnsiteScoreDetails);
                        await _context.SaveChangesAsync();
                    }
                }

                facility.StatusDetails = await _context.Statuses
                    .AsNoTracking()
                    .Include(e => e.SourceStatus)
                    .Include(e => e.SoilStatus)
                    .Include(e => e.GroundwaterStatus)
                    .Include(e => e.OverallStatus)
                    .Include(e => e.FundingSource)
                    .Include(e => e.GAPSAssessment)
                    .Include(e => e.AbandonedInactive)
                    .Where(e => e.FacilityId == id)
                    .FirstOrDefaultAsync();
                if (facility.StatusDetails == null)
                {
                    facility.StatusDetails = new Status(facility.Id);
                    await _context.Statuses.AddAsync(facility.StatusDetails);
                }
            }

            if (facility.FacilityType.Name == "VRP" || facility.FacilityType.Name == "HSI" ||
                facility.FacilityStatus.Name == "COMPLAINT" || facility.FacilityStatus.Name == "Event Tracking On")
            {
                facility.Events = await _context.Events
                    .AsNoTracking()
                    .Include(e => e.EventType)
                    .Include(e => e.ActionTaken)
                    .Include(e => e.ComplianceOfficer)
                    .Include(e => e.EventContractor)
                    .Where(e => e.FacilityId == id)
                    .ToListAsync();

                facility.Events = facility.Events
                    .OrderBy(e => e.StartDate)
                    .ThenBy(e => e.CompletionDate)
                    .GroupBy(e => e.ParentId?.ToString() ?? string.Empty)
                    .SelectMany(g => g)
                    .ToList();
            }

            var facilityDetail = new FacilityDetailDto(facility);

            if (!string.IsNullOrEmpty(facilityDetail.FileLabel))
            {
                facilityDetail.Cabinets = (await _context.GetCabinetListAsync(false))
                    .GetCabinetsForFile(facilityDetail.FileLabel);
            }

            return facilityDetail;
        }

        [SuppressMessage("Critical Code Smell", "S3776:Cognitive Complexity of methods should not be too high",
            Justification = "<Pending>")]
        private IQueryable<Facility> QueryFacilities(FacilitySpec spec) => _context.Facilities.AsNoTracking()
            .Where(e => string.IsNullOrEmpty(spec.Name) || e.Name.Contains(spec.Name))
            .Where(e => !spec.CountyId.HasValue || e.County.Id == spec.CountyId.Value)
            .Where(e => spec.ShowDeleted || e.Active)
            .Where(e => !spec.ShowPendingOnly || !e.DeterminationLetterDate.HasValue)
            .Where(e => string.IsNullOrEmpty(spec.FacilityNumber) || e.FacilityNumber.Contains(spec.FacilityNumber))
            .Where(e => !spec.FacilityStatusId.HasValue || e.FacilityStatus.Id.Equals(spec.FacilityStatusId))
            .Where(e => spec.FacilityTypeId == null || spec.FacilityTypeId.Count == 0 || spec.FacilityTypeId.Contains(e.FacilityType.Id))
            .Where(e => !spec.BudgetCodeId.HasValue || e.BudgetCode.Id.Equals(spec.BudgetCodeId))
            .Where(e =>
                !spec.OrganizationalUnitId.HasValue || e.OrganizationalUnit.Id.Equals(spec.OrganizationalUnitId))
            .Where(e => !spec.ComplianceOfficerId.HasValue || e.ComplianceOfficer.Id.Equals(spec.ComplianceOfficerId))
            .Where(e => string.IsNullOrEmpty(spec.FileLabel) || e.File.FileLabel.Contains(spec.FileLabel))
            .Where(e => !spec.LocationClassId.HasValue ||
                        e.LocationDetails.LocationClass.Id.Equals(spec.LocationClassId))
            .Where(e => !spec.AdditionalOrgUnitId.HasValue ||
                        e.HsrpFacilityProperties.OrganizationalUnit.Id.Equals(spec.AdditionalOrgUnitId))
            .Where(e => !spec.UEC || e.StatusDetails.UEC.Equals(spec.UEC))
            .Where(e => !spec.Liens || e.StatusDetails.Lien.Equals(spec.Liens))
            .Where(e => !spec.FinancialAssurance || e.StatusDetails.FinancialAssurance.Equals(spec.FinancialAssurance))
            .Where(e => !spec.Landfills || e.StatusDetails.LandFill.Equals(spec.Landfills))
            .Where(e => !spec.ISWQS || e.StatusDetails.ISWQS.Equals(spec.ISWQS))
            .Where(e => string.IsNullOrEmpty(spec.Location) || e.Location.Contains(spec.Location))
            .Where(e => string.IsNullOrEmpty(spec.Address) || e.Address.Contains(spec.Address))
            .Where(e => string.IsNullOrEmpty(spec.City) || e.City.Contains(spec.City))
            .Where(e => string.IsNullOrEmpty(spec.State) || e.State.Contains(spec.State))
            .Where(e => string.IsNullOrEmpty(spec.PostalCode) || e.PostalCode.Contains(spec.PostalCode));

        private static IOrderedQueryable<Facility> OrderFacilityQuery(
            IQueryable<Facility> included, FacilitySort sortBy) =>
            sortBy switch
            {
                FacilitySort.NameDesc => included.OrderByDescending(e => e.Name)
                    .ThenByDescending(e => e.FacilityNumber),
                FacilitySort.Address => included.OrderBy(e => e.Address)
                    .ThenBy(e => e.City).ThenBy(e => e.State)
                    .ThenBy(e => e.Name),
                FacilitySort.AddressDesc => included.OrderByDescending(e => e.Address)
                    .ThenByDescending(e => e.City).ThenByDescending(e => e.State)
                    .ThenByDescending(e => e.Name),
                FacilitySort.FacilityNumber => included.OrderBy(e => e.FacilityNumber)
                    .ThenBy(e => e.Name),
                FacilitySort.FacilityNumberDesc => included.OrderByDescending(e => e.FacilityNumber)
                    .ThenByDescending(e => e.Name),
                FacilitySort.FileLabel => included.OrderBy(e => e.File.FileLabel)
                    .ThenBy(e => e.Name),
                FacilitySort.FileLabelDesc => included.OrderByDescending(e => e.File.FileLabel)
                    .ThenByDescending(e => e.Name),
                FacilitySort.RNDateReceived => included.OrderBy(e => e.RNDateReceived)
                    .ThenBy(e => e.FacilityNumber),
                FacilitySort.RNDateReceivedDesc => included.OrderByDescending(e => e.RNDateReceived)
                    .ThenByDescending(e => e.FacilityNumber),
                // FacilitySort.Name
                _ => included.OrderBy(e => e.Name)
                    .ThenBy(e => e.FacilityNumber)
            };

        public Task<int> CountAsync(FacilitySpec spec)
        {
            var queried = QueryFacilities(spec);
            return queried.CountAsync();
        }

        public async Task<PaginatedList<FacilitySummaryDto>> GetFacilityPaginatedListAsync(
            FacilitySpec spec, int pageNumber, int pageSize)
        {
            Prevent.NegativeOrZero(pageNumber, nameof(pageNumber));
            Prevent.NegativeOrZero(pageSize, nameof(pageSize));

            var queried = QueryFacilities(spec);

            var included = queried
                .Include(e => e.File)
                .Include(e => e.RetentionRecords)
                .Include(e => e.FacilityType);

            var ordered = OrderFacilityQuery(included, spec.SortBy);

            var items = await ordered
                .Skip((pageNumber - 1) * pageSize).Take(pageSize)
                .Select(e => new FacilitySummaryDto(e))
                .ToListAsync();

            var cabinets = await _context.GetCabinetListAsync(false);
            foreach (var item in items)
            {
                if (!string.IsNullOrEmpty(item.FileLabel))
                {
                    item.Cabinets = cabinets.GetCabinetsForFile(item.FileLabel);
                }
            }

            var totalCount = await queried.CountAsync();
            return new PaginatedList<FacilitySummaryDto>(items, totalCount, pageNumber, pageSize);
        }

        public async Task<IReadOnlyList<FacilityDetailDto>> GetFacilityDetailListAsync(FacilitySpec spec,
            bool loadHSI = false)
        {
            var queried = QueryFacilities(spec);

            var included = queried
                .Include(e => e.County)
                .Include(e => e.FacilityStatus)
                .Include(e => e.FacilityType)
                .Include(e => e.BudgetCode)
                .Include(e => e.OrganizationalUnit)
                .Include(e => e.ComplianceOfficer)
                .Include(e => e.File)
                .Include(e => e.RetentionRecords);

            var ordered = OrderFacilityQuery(included, spec.SortBy);

            var items = await ordered.Select(e => new FacilityDetailDto(e)).ToListAsync();

            var cabinets = await _context.GetCabinetListAsync(false);

            foreach (var item in items)
            {
                if (!string.IsNullOrEmpty(item.FileLabel))
                {
                    item.Cabinets = cabinets.GetCabinetsForFile(item.FileLabel);
                }

                if (loadHSI)
                {
                    var hsrpProperties = await _context.GetHsrpPropertiesAsync(item.Id);
                    item.HsrpFacilityPropertyDetails = hsrpProperties;
                }
            }

            return items;
        }

        public async Task<List<FacilityDetailDto>> GetFacilityListForCoDeleteAsync(Guid complianceOfficerId)
        {
            var facilities = await _context.Facilities.AsNoTracking()
                .Include(e => e.County)
                .Include(e => e.FacilityStatus)
                .Include(e => e.FacilityType)
                .Include(e => e.BudgetCode)
                .Include(e => e.OrganizationalUnit)
                .Include(e => e.ComplianceOfficer)
                .Include(e => e.HsrpFacilityProperties)
                .ThenInclude(e => e.ComplianceOfficer)
                .Include(e => e.Events)
                .ThenInclude(e => e.ComplianceOfficer)
                .Where(e => e.ComplianceOfficerId == complianceOfficerId || e.HsrpFacilityProperties.ComplianceOfficerId == complianceOfficerId || e.Events.Any(ev => ev.ComplianceOfficerId == complianceOfficerId))
                .OrderBy(e => e.Name)
                .ToListAsync();

            var facilityDetails = new List<FacilityDetailDto>();

            foreach (var facility in facilities)
            {
                var facilityDetail = new FacilityDetailDto(facility);
                facilityDetails.Add(facilityDetail);
            }

            return facilityDetails;
        }


        public async Task<IReadOnlyList<FacilityMapSummaryDto>> GetFacilityListAsync(FacilityMapSpec spec)
        {
            var conn = _context.Database.GetDbConnection();
            var TypeList = "[]";
            if (spec.FacilityTypeId != null)
            {
                TypeList = JsonSerializer.Serialize(spec.FacilityTypeId);
            }

            return (await conn.QueryAsync<FacilityMapSummaryDto>("dbo.getNearbyFacilities",
                new { Active = !spec.ShowDeleted, spec.Latitude, spec.Longitude, spec.Radius, TypeList },
                commandType: CommandType.StoredProcedure)).ToList();
        }

        public async Task<IEnumerable<RetentionRecordDetailDto>> GetRetentionRecordsListAsync(FacilitySpec spec)
        {
            var queried = QueryFacilities(spec);

            var included = queried
                .Include(e => e.RetentionRecords);

            var ordered = OrderFacilityQuery(included, spec.SortBy);

            // create a List<RetentionRecord>
            var retentionRecordsList = await ordered.SelectMany(e => e.RetentionRecords).ToListAsync();

            // convert the List<RetentionRecord> to IEnumerable<RetentionRecordDetailDto>
            var returnList = from retentionRecord in retentionRecordsList
                             select new RetentionRecordDetailDto(retentionRecord);

            return returnList;
        }

        public Task<Guid> CreateFacilityAsync(FacilityCreateDto newFacility)
        {
            if (newFacility.FacilityTypeName != "RN" && string.IsNullOrWhiteSpace(newFacility.FacilityNumber))
            {
                throw new ArgumentException("Facility Number is required.");
            }

            if (string.IsNullOrWhiteSpace(newFacility.FileLabel) &&
                Data.Counties.TrueForAll(e => e.Id != newFacility.CountyId))
            {
                throw new ArgumentException($"County ID {newFacility.CountyId} does not exist.");
            }

            return CreateFacilityInternalAsync(newFacility);
        }

        private async Task<Guid> CreateFacilityInternalAsync(FacilityCreateDto newFacility)
        {
            if (await FacilityNumberExists(newFacility.FacilityNumber, newFacility.FacilityTypeId))
            {
                throw new ArgumentException($"Facility Number '{newFacility.FacilityNumber}' already exists.");
            }

            if (string.IsNullOrEmpty(newFacility.FacilityNumber) && newFacility.FacilityTypeName == "RN" &&
                newFacility.FacilityStatusName != "COMPLAINT")
            {
                newFacility.FacilityNumber = await CreateRNFacilityNumberInternalAsync();
            }

            File file;

            if (string.IsNullOrWhiteSpace(newFacility.FileLabel))
            {
                // If File Label is empty, generate new File
                file = await CreateFileInternal(newFacility.CountyId);
            }
            else
            {
                // Otherwise, if File Label is provided, make sure it exists
                file = await _context.Files.SingleOrDefaultAsync(e => e.FileLabel == newFacility.FileLabel);
                if (file == null) throw new ArgumentException($"File Label {newFacility.FileLabel} does not exist.");
            }

            Facility newFac = new Facility(newFacility)
            {
                File = file
            };

            if (newFac.FacilityType?.Name == "HSI")
            {
                // Create placeholder objects in new HSI Facility
                newFac.HsrpFacilityProperties = new HsrpFacilityProperties(newFac.Id);
                newFac.LocationDetails = new Location(newFac.Id);
                newFac.ScoreDetails = new Score(newFac.Id);
                newFac.GroundwaterScoreDetails = new GroundwaterScore(newFac.Id);
                newFac.OnsiteScoreDetails = new OnsiteScore(newFac.Id);
                newFac.StatusDetails = new Status(newFac.Id);
            }

            await _context.Facilities.AddAsync(newFac);
            await _context.SaveChangesAsync();

            return newFac.Id;
        }

        private async Task<string> CreateRNFacilityNumberInternalAsync()
        {
            var prefix = "RN";
            var nextInSequence = 1;
            var NextNumber = await _context.Facilities.AsNoTracking()
                .Where(e => e.FacilityNumber.StartsWith(prefix))
                .Select(e => int.Parse(e.FacilityNumber.Substring(2, 4)))
                .ToListAsync();
            nextInSequence = NextNumber.Count == 0 ? 1 : NextNumber.Max() + 1;
            var NewFacilityNumber = string.Concat(prefix, nextInSequence);
            return NewFacilityNumber;
        }

        public Task UpdateFacilityAsync(Guid id, FacilityEditDto facilityUpdates)
        {
            if (string.IsNullOrWhiteSpace(facilityUpdates.FacilityNumber))
            {
                throw new ArgumentException("Facility Number is required.");
            }

            if (string.IsNullOrWhiteSpace(facilityUpdates.FileLabel) &&
                Data.Counties.TrueForAll(e => e.Id != facilityUpdates.CountyId))
            {
                throw new ArgumentException($"County ID {facilityUpdates.CountyId} does not exist.");
            }

            return UpdateFacilityInternalAsync(id, facilityUpdates);
        }

        private async Task UpdateFacilityInternalAsync(Guid id, FacilityEditDto facilityUpdates)
        {
            var facility = await _context.Facilities.FindAsync(id);

            if (facility == null)
            {
                throw new ArgumentException("Facility ID not found.", nameof(id));
            }

            if (string.IsNullOrWhiteSpace(facilityUpdates.FileLabel))
            {
                // Generate new File if File Label is empty
                facility.File = await CreateFileInternal(facilityUpdates.CountyId);
            }
            else
            {
                // Otherwise, if File Label is provided and different from existing label, make sure it exists
                var oldFile = await _context.Files.FindAsync(facility.FileId);
                if (oldFile is null || facilityUpdates.FileLabel != oldFile.FileLabel)
                {
                    var file = await _context.Files.SingleOrDefaultAsync(e => e.FileLabel == facilityUpdates.FileLabel);
                    if (file == null)
                        throw new ArgumentException($"File Label {facilityUpdates.FileLabel} does not exist.");
                    facility.File = file;
                    facility.FileId = file?.Id;
                }
            }

            facility.CountyId = facilityUpdates.CountyId;
            facility.FacilityNumber = facilityUpdates.FacilityNumber;
            facility.Name = facilityUpdates.Name;
            facility.FacilityStatusId = facilityUpdates.FacilityStatusId;
            facility.FacilityTypeId = facilityUpdates.FacilityTypeId;
            facility.BudgetCodeId = facilityUpdates.BudgetCodeId;
            facility.OrganizationalUnitId = facilityUpdates.OrganizationalUnitId;
            facility.ComplianceOfficerId = facilityUpdates.ComplianceOfficerId;
            facility.Location = facilityUpdates.Location;
            facility.Address = facilityUpdates.Address;
            facility.City = facilityUpdates.City;
            facility.State = facilityUpdates.State;
            facility.PostalCode = facilityUpdates.PostalCode;
            facility.Latitude = facilityUpdates.Latitude;
            facility.Longitude = facilityUpdates.Longitude;
            // New for all Facilities
            facility.HasERecord = facilityUpdates.HasERecord;
            facility.Comments = facilityUpdates.Comments;
            // added for release notifications
            facility.HSInumber = facilityUpdates.HSInumber;
            facility.DeterminationLetterDate = facilityUpdates.DeterminationLetterDate;
            facility.PreRQSMcleanup = facilityUpdates.PreRQSMcleanup;
            facility.ImageChecked = facilityUpdates.ImageChecked;
            facility.DeferredOnSiteScoring = facilityUpdates.DeferredOnSiteScoring;
            facility.AdditionalDataRequested = facilityUpdates.AdditionalDataRequested;
            facility.VRPReferral = facilityUpdates.VRPReferral;
            facility.RNDateReceived = facilityUpdates.RNDateReceived;
            // ******************
            facility.IsRetained = facilityUpdates.IsRetained;

            await _context.SaveChangesAsync();
        }

        private async Task<File> CreateFileInternal(int countyId)
        {
            // Generate new File
            var nextSequence = await GetNextSequenceForCountyAsync(countyId);
            var file = new File(countyId, nextSequence);
            await _context.Files.AddAsync(file);
            return file;
        }

        public async Task<int> GetNextSequenceForCountyAsync(int countyId)
        {
            var countyString = File.CountyString(countyId);
            var allSequencesForCounty = await _context.Files.AsNoTracking()
                .Where(e => e.FileLabel.StartsWith(countyString))
                .Select(e => int.Parse(e.FileLabel.Substring(4, 4)))
                .ToListAsync();
            return allSequencesForCounty.Count == 0 ? 1 : allSequencesForCounty.Max() + 1;
        }

        public async Task DeleteFacilityAsync(Guid id)
        {
            var facility = await _context.Facilities.FindAsync(id);

            if (facility == null)
            {
                throw new ArgumentException("Facility ID not found.", nameof(id));
            }

            facility.Active = false;
            await _context.SaveChangesAsync();
        }

        public async Task UndeleteFacilityAsync(Guid id)
        {
            var facility = await _context.Facilities.FindAsync(id);

            if (facility == null)
            {
                throw new ArgumentException("Facility ID not found.", nameof(id));
            }

            facility.Active = true;
            await _context.SaveChangesAsync();
        }

        public Task<bool> FacilityNumberExists(string facilityNumber, Guid facilityTypeId, Guid? ignoreId = null) =>
            _context.Facilities.AnyAsync(e =>
                e.FacilityNumber == facilityNumber
                && e.FacilityTypeId == facilityTypeId
                && (!ignoreId.HasValue || e.Id != ignoreId.Value));

        public Task<bool> DuplicateFacilityNumberExists(string newFacilityNumber, Guid oldFacilityId,
            Guid facilityTypeId) => _context.Facilities.AnyAsync(e => e.FacilityNumber == newFacilityNumber
                                                                      && e.Id != oldFacilityId
                                                                      && e.FacilityTypeId == facilityTypeId);

        public Task<bool> FileLabelExists(string fileLabel) =>
            _context.Files.AnyAsync(e => e.FileLabel == fileLabel);

        // Retention Records

        public Task<bool> RetentionRecordExistsAsync(Guid id) =>
            _context.RetentionRecords.AnyAsync(e => e.Id == id);

        public async Task<RetentionRecordDetailDto> GetRetentionRecordAsync(Guid id)
        {
            var record = await _context.RetentionRecords.FindAsync(id);
            return record == null ? null : new RetentionRecordDetailDto(record);
        }

        public async Task<Guid> CreateRetentionRecordAsync(Guid facilityId, RetentionRecordCreateDto create)
        {
            var record = new RetentionRecord(facilityId, create);
            await _context.RetentionRecords.AddAsync(record);
            await _context.SaveChangesAsync();
            return record.Id;
        }

        public async Task UpdateRetentionRecordAsync(Guid id, RetentionRecordEditDto edit)
        {
            var record = await _context.RetentionRecords.FindAsync(id);

            if (record == null)
            {
                throw new ArgumentException("Retention Record ID not found.", nameof(id));
            }

            record.Active = edit.Active;
            record.BoxNumber = edit.BoxNumber;
            record.ConsignmentNumber = edit.ConsignmentNumber;
            record.EndYear = edit.EndYear;
            record.RetentionSchedule = edit.RetentionSchedule;
            record.ShelfNumber = edit.ShelfNumber;
            record.StartYear = edit.StartYear;

            await _context.SaveChangesAsync();
        }

        public async Task<FacilityBasicDto> GetFacilityForRetentionRecord(Guid recordId)
        {
            var record = await _context.RetentionRecords.FindAsync(recordId);

            if (record == null)
            {
                throw new ArgumentException("Retention Record ID not found.", nameof(recordId));
            }

            var facility = await _context.Facilities.AsNoTracking()
                .Include(e => e.County)
                .Include(e => e.OrganizationalUnit)
                .Include(e => e.ComplianceOfficer)
                .Include(e => e.File)
                .SingleOrDefaultAsync(e => e.Id == record.FacilityId);

            if (facility == null)
            {
                throw new ArgumentException("Facility not found for Retention Record.");
            }

            return new FacilityBasicDto(facility);
        }

        #region IDisposable Support

        private bool _disposedValue;

        protected virtual void Dispose(bool disposing)
        {
            if (_disposedValue) return;

            if (disposing)
            {
                // dispose managed state (managed objects)
                _context.Dispose();
            }

            // free unmanaged resources (unmanaged objects) and override finalizer
            // set large fields to null
            _disposedValue = true;
        }

        // override finalizer only if 'Dispose(bool disposing)' has code to free unmanaged resources
        ~FacilityRepository()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: false);
        }

        public void Dispose()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        #endregion
    }
}
