namespace CampusOne.Models
{
    public class AcademicGroupSubject
    {
        public int AcademicGroupId { get; set; }
        public AcademicGroup? AcademicGroup { get; set; }

        public int SubjectId { get; set; }
        public Subject? Subject { get; set; }
    }
}

