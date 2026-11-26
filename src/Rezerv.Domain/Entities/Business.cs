using System;
using System.Collections.Generic;
using System.Text;

namespace Rezerv.Domain.Entities
{
    public class Business
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public ICollection<TimetableSchedule> TimetableSchedules { get; set; }
            = new List<TimetableSchedule>();

        public ICollection<PackageDefinition> PackageDefinitions { get; set; }
            = new List<PackageDefinition>();

        public ICollection<UserPackage> UserPackages { get; set; }
            = new List<UserPackage>();
    }
}
