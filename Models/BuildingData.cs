using System.Collections.Generic;
using Newtonsoft.Json;

namespace AsBuilt.Models
{
    public class BuildingData
    {
        [JsonProperty("project")]
        public ProjectInfo Project { get; set; }

        [JsonProperty("levels")]
        public List<LevelData> Levels { get; set; }

        [JsonProperty("materials")]
        public Dictionary<string, MaterialDefinition> Materials { get; set; }

        [JsonProperty("dimension_validations")]
        public List<DimensionValidationSet> DimensionValidations { get; set; }
    }

    public class ProjectInfo
    {
        [JsonProperty("address")]
        public string Address { get; set; }

        [JsonProperty("measurement_date")]
        public string MeasurementDate { get; set; }

        [JsonProperty("units")]
        public string Units { get; set; }

        [JsonProperty("coordinate_system")]
        public string CoordinateSystem { get; set; }
    }

    public class LevelData
    {
        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("elevation")]
        public double Elevation { get; set; }

        [JsonProperty("floor_to_floor")]
        public double FloorToFloor { get; set; }

        [JsonProperty("walls")]
        public List<WallData> Walls { get; set; }
    }

    public class WallData
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("type")]
        public string Type { get; set; }

        [JsonProperty("thickness")]
        public double Thickness { get; set; }

        [JsonProperty("material")]
        public string Material { get; set; }

        [JsonProperty("start")]
        public double[] Start { get; set; }

        [JsonProperty("end")]
        public double[] End { get; set; }

        [JsonProperty("height")]
        public double Height { get; set; }

        [JsonProperty("openings")]
        public List<OpeningData> Openings { get; set; }
    }

    public class OpeningData
    {
        [JsonProperty("type")]
        public string Type { get; set; }

        [JsonProperty("offset")]
        public double Offset { get; set; }

        [JsonProperty("width")]
        public double Width { get; set; }

        [JsonProperty("height")]
        public double Height { get; set; }

        [JsonProperty("sill")]
        public double Sill { get; set; }
    }

    public class MaterialDefinition
    {
        [JsonProperty("layers")]
        public List<MaterialLayer> Layers { get; set; }

        [JsonProperty("has_siding")]
        public bool HasSiding { get; set; }
    }

    public class MaterialLayer
    {
        [JsonProperty("material")]
        public string Material { get; set; }

        [JsonProperty("thickness")]
        public double Thickness { get; set; }
    }

    public class DimensionValidationSet
    {
        [JsonProperty("level")]
        public string Level { get; set; }

        [JsonProperty("dimensions")]
        public List<DimensionValidation> Dimensions { get; set; }
    }

    public class DimensionValidation
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("description")]
        public string Description { get; set; }

        [JsonProperty("point")]
        public double[] Point { get; set; }

        [JsonProperty("direction")]
        public double[] Direction { get; set; }

        [JsonProperty("expected")]
        public double? Expected { get; set; }

        [JsonProperty("tolerance")]
        public double Tolerance { get; set; }

        [JsonProperty("offset")]
        public double[] Offset { get; set; }
    }
}