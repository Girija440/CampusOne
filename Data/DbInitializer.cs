
using CampusOne.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CampusOne.Data
{
    public static class DbInitializer
    {
        private sealed record TestAccountSpec(
            string Email,
            string FullName,
            string Role,
            string[] PasswordKeys);

        private static readonly string[] Roles =
        {
            "Admin",
            "Teacher",
            "Parent",
            "Student"
        };

        public static async Task InitializeAsync(
            ApplicationDbContext context,
            RoleManager<IdentityRole> roleManager,
            UserManager<ApplicationUser> userManager,
            IConfiguration configuration,
            IHostEnvironment environment,
            ILogger logger)
        {
            await EnsureRolesAsync(roleManager);
            await EnsureCurrentAcademicYearAsync(context, configuration);

            if (environment.IsDevelopment())
            {
                await EnsureTestAccountsAsync(context, userManager, roleManager, configuration, logger);
                await SeedIndianSchoolStructureAsync(context, logger);
            }
        }

        private static async Task EnsureCurrentAcademicYearAsync(
            ApplicationDbContext context,
            IConfiguration configuration)
        {
            if (await context.AcademicYears.AnyAsync())
            {
                return;
            }

            var yearName = configuration["AcademicSettings:CurrentAcademicYear"] ?? "2026-2027";
            context.AcademicYears.Add(new AcademicYear
            {
                Name = yearName,
                StartDate = new DateTime(2026, 6, 1),
                EndDate = new DateTime(2027, 5, 31),
                IsCurrent = true
            });
            await context.SaveChangesAsync();
        }

        private static async Task EnsureRolesAsync(RoleManager<IdentityRole> roleManager)
        {
            foreach (var role in Roles)
            {
                if (await roleManager.RoleExistsAsync(role))
                {
                    continue;
                }

                var result = await roleManager.CreateAsync(new IdentityRole(role));
                if (!result.Succeeded)
                {
                    var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                    throw new InvalidOperationException($"Unable to create role '{role}': {errors}");
                }
            }
        }

        private static async Task EnsureTestAccountsAsync(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            IConfiguration configuration,
            ILogger logger)
        {
            var adminEmail = configuration["AdminSeed:Email"] ?? "admin@campusone.local";
            var adminFullName = configuration["AdminSeed:FullName"] ?? "CampusOne Administrator";

            var specs = new[]
            {
                new TestAccountSpec(
                    adminEmail,
                    adminFullName,
                    "Admin",
                    new[] { "TestAccounts:AdminPassword", "AdminSeed:Password" }),
                new TestAccountSpec(
                    configuration["TestAccounts:TeacherEmail"] ?? "teacher@campusone.local",
                    configuration["TestAccounts:TeacherFullName"] ?? "CampusOne Teacher",
                    "Teacher",
                    new[] { "TestAccounts:TeacherPassword" }),
                new TestAccountSpec(
                    configuration["TestAccounts:ParentEmail"] ?? "parent@campusone.local",
                    configuration["TestAccounts:ParentFullName"] ?? "CampusOne Parent",
                    "Parent",
                    new[] { "TestAccounts:ParentPassword" }),
                new TestAccountSpec(
                    configuration["TestAccounts:StudentEmail"] ?? "student@campusone.local",
                    configuration["TestAccounts:StudentFullName"] ?? "CampusOne Student",
                    "Student",
                    new[] { "TestAccounts:StudentPassword" })
            };

            foreach (var spec in specs)
            {
                if (!await roleManager.RoleExistsAsync(spec.Role))
                {
                    logger.LogWarning(
                        "Expected Identity role '{Role}' does not exist; skipping account '{Email}'.",
                        spec.Role,
                        spec.Email);
                    continue;
                }

                var existingUser = await userManager.FindByEmailAsync(spec.Email);
                if (existingUser != null)
                {
                    if (!await userManager.IsInRoleAsync(existingUser, spec.Role))
                    {
                        var addRoleResult = await userManager.AddToRoleAsync(existingUser, spec.Role);
                        if (!addRoleResult.Succeeded)
                        {
                            var errors = string.Join(", ", addRoleResult.Errors.Select(e => e.Description));
                            logger.LogError(
                                "Failed to assign role '{Role}' to existing user '{Email}': {Errors}",
                                spec.Role,
                                spec.Email,
                                errors);
                        }
                        else
                        {
                            logger.LogInformation(
                                "Verified and assigned missing role '{Role}' to existing account '{Email}'.",
                                spec.Role,
                                spec.Email);
                        }
                    }
                    else
                    {
                        logger.LogInformation(
                            "Verified existing account '{Email}' already has role '{Role}'.",
                            spec.Email,
                            spec.Role);
                    }

                    await EnsureDomainProfileAsync(context, existingUser, spec.Role);
                    continue;
                }

                var password = ResolvePassword(configuration, spec.PasswordKeys);
                if (string.IsNullOrWhiteSpace(password))
                {
                    logger.LogWarning(
                        "No password configured in User Secrets or environment variables ({Key}) for test account '{Email}'. Skipping account creation.",
                        spec.PasswordKeys[0],
                        spec.Email);
                    continue;
                }

                var user = new ApplicationUser
                {
                    UserName = spec.Email,
                    Email = spec.Email,
                    FullName = spec.FullName,
                    IsActive = true,
                    EmailConfirmed = true,
                    CreatedAt = DateTime.UtcNow
                };

                var createResult = await userManager.CreateAsync(user, password);
                if (!createResult.Succeeded)
                {
                    var errors = string.Join(", ", createResult.Errors.Select(e => e.Description));
                    logger.LogError(
                        "Unable to create test account '{Email}': {Errors}",
                        spec.Email,
                        errors);
                    continue;
                }

                var roleResult = await userManager.AddToRoleAsync(user, spec.Role);
                if (!roleResult.Succeeded)
                {
                    var errors = string.Join(", ", roleResult.Errors.Select(e => e.Description));
                    logger.LogError(
                        "Created account '{Email}' but failed to assign role '{Role}': {Errors}",
                        spec.Email,
                        spec.Role,
                        errors);
                    continue;
                }

                logger.LogInformation(
                    "Provisioned test account '{Email}' with role '{Role}'.",
                    spec.Email,
                    spec.Role);

                await EnsureDomainProfileAsync(context, user, spec.Role);
            }
        }

        private static async Task EnsureDomainProfileAsync(
            ApplicationDbContext context,
            ApplicationUser user,
            string role)
        {
            if (role == "Parent")
            {
                var existingParent = await context.Parents.FirstOrDefaultAsync(p => p.UserId == user.Id || p.Email == user.Email);
                if (existingParent == null)
                {
                    context.Parents.Add(new Parent
                    {
                        FullName = user.FullName,
                        Mobile = string.IsNullOrWhiteSpace(user.PhoneNumber) ? "9000000001" : user.PhoneNumber,
                        Email = user.Email,
                        UserId = user.Id
                    });
                    await context.SaveChangesAsync();
                }
                else if (string.IsNullOrWhiteSpace(existingParent.UserId))
                {
                    existingParent.UserId = user.Id;
                    await context.SaveChangesAsync();
                }
            }
            else if (role == "Teacher")
            {
                var existingTeacher = await context.Teachers.FirstOrDefaultAsync(t => t.UserId == user.Id || t.Email == user.Email);
                if (existingTeacher == null)
                {
                    context.Teachers.Add(new Teacher
                    {
                        EmployeeNumber = "EMP-2026-0001",
                        FullName = user.FullName,
                        Email = user.Email ?? string.Empty,
                        Mobile = string.IsNullOrWhiteSpace(user.PhoneNumber) ? "9000000002" : user.PhoneNumber,
                        Designation = "Senior Faculty",
                        JoiningDate = DateTime.Today,
                        IsActive = true,
                        UserId = user.Id
                    });
                    await context.SaveChangesAsync();
                }
                else if (string.IsNullOrWhiteSpace(existingTeacher.UserId))
                {
                    existingTeacher.UserId = user.Id;
                    await context.SaveChangesAsync();
                }
            }
            else if (role == "Student")
            {
                var existingStudent = await context.Students.FirstOrDefaultAsync(s => s.UserId == user.Id || (user.Email != null && s.Email == user.Email));
                if (existingStudent == null)
                {
                    var firstClass = await context.AcademicClasses
                        .Where(c => c.IsActive)
                        .OrderBy(c => c.DisplayOrder == 0 ? int.MaxValue : c.DisplayOrder)
                        .ThenBy(c => c.Id)
                        .FirstOrDefaultAsync();
                    if (firstClass != null)
                    {
                        var firstSectionId = await context.Sections
                            .Where(sec => sec.AcademicClassId == firstClass.Id && sec.IsActive)
                            .OrderBy(sec => sec.Name)
                            .ThenBy(sec => sec.Id)
                            .Select(sec => (int?)sec.Id)
                            .FirstOrDefaultAsync();

                        var year = DateTime.UtcNow.Year;
                        var prefix = $"STU-{year}-";
                        var existingNums = await context.Students
                            .Where(s => s.AdmissionNumber.StartsWith(prefix))
                            .Select(s => s.AdmissionNumber)
                            .ToListAsync();
                        var maxSeq = 0;
                        foreach (var code in existingNums)
                        {
                            if (int.TryParse(code.Substring(prefix.Length), out var n) && n > maxSeq) maxSeq = n;
                        }

                        var parts = (user.FullName ?? "CampusOne Student").Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                        context.Students.Add(new Student
                        {
                            AdmissionId = null,
                            AdmissionNumber = $"{prefix}{(maxSeq + 1):D4}",
                            FirstName = parts.Length > 0 ? parts[0] : "CampusOne",
                            LastName = parts.Length > 1 ? parts[1] : "Student",
                            DateOfBirth = new DateTime(2012, 1, 1),
                            Gender = "Other",
                            Email = user.Email,
                            UserId = user.Id,
                            AcademicClassId = firstClass.Id,
                            SectionId = firstSectionId,
                            EnrollmentDate = DateTime.Today,
                            IsActive = true
                        });
                        await context.SaveChangesAsync();
                    }
                }
                else if (string.IsNullOrWhiteSpace(existingStudent.UserId))
                {
                    existingStudent.UserId = user.Id;
                    await context.SaveChangesAsync();
                }
            }
        }

        private static string? ResolvePassword(IConfiguration configuration, string[] keys)
        {
            foreach (var key in keys)
            {
                var value = configuration[key];
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value;
                }
            }

            return null;
        }

        private static async Task SeedIndianSchoolStructureAsync(
            ApplicationDbContext context,
            ILogger logger)
        {
            var currentYear = await context.AcademicYears
                .OrderByDescending(y => y.IsCurrent)
                .ThenBy(y => y.Id)
                .FirstOrDefaultAsync();
            if (currentYear == null) return;

            // 1. Standards 1st to 12th
            var standardNames = new (int Order, string Name, bool IsHigherSecondary)[]
            {
                (1, "1st Standard", false),
                (2, "2nd Standard", false),
                (3, "3rd Standard", false),
                (4, "4th Standard", false),
                (5, "5th Standard", false),
                (6, "6th Standard", false),
                (7, "7th Standard", false),
                (8, "8th Standard", false),
                (9, "9th Standard", false),
                (10, "10th Standard", false),
                (11, "11th Standard", true),
                (12, "12th Standard", true)
            };

            var standardsByOrder = new Dictionary<int, AcademicClass>();
            foreach (var (order, name, isHs) in standardNames)
            {
                var existing = await context.AcademicClasses
                    .FirstOrDefaultAsync(c => c.AcademicYearId == currentYear.Id && c.Name == name);
                if (existing == null)
                {
                    existing = new AcademicClass
                    {
                        Name = name,
                        DisplayOrder = order,
                        IsHigherSecondary = isHs,
                        AcademicYearId = currentYear.Id,
                        IsActive = true,
                        IsDemoData = true
                    };
                    context.AcademicClasses.Add(existing);
                    await context.SaveChangesAsync();
                }
                else if (existing.DisplayOrder != order || existing.IsHigherSecondary != isHs)
                {
                    existing.DisplayOrder = order;
                    existing.IsHigherSecondary = isHs;
                    await context.SaveChangesAsync();
                }
                standardsByOrder[order] = existing;
            }

            // 2. Named Indian Teachers (12 faculty)
            var teacherDefs = new (string EmpNo, string Name, string Email, string Mobile, string Designation)[]
            {
                ("EMP-IND-001", "Kavitha", "kavitha.staff@campusone.local", "9840100001", "Primary Class Teacher"),
                ("EMP-IND-002", "Meena", "meena.staff@campusone.local", "9840100002", "Primary Tamil & English Teacher"),
                ("EMP-IND-003", "Priya", "priya.staff@campusone.local", "9840100003", "Primary Mathematics Teacher"),
                ("EMP-IND-004", "Anitha", "anitha.staff@campusone.local", "9840100004", "Primary Science Teacher"),
                ("EMP-IND-005", "Divya", "divya.staff@campusone.local", "9840100005", "Upper Primary Coordinator"),
                ("EMP-IND-006", "Revathi", "revathi.staff@campusone.local", "9840100006", "High School Mathematics HOD"),
                ("EMP-IND-007", "Lakshmi", "lakshmi.staff@campusone.local", "9840100007", "Senior Tamil Teacher"),
                ("EMP-IND-008", "Suresh", "suresh.staff@campusone.local", "9840100008", "Senior Physics Teacher"),
                ("EMP-IND-009", "Aravind", "aravind.staff@campusone.local", "9840100009", "Senior Chemistry Teacher"),
                ("EMP-IND-010", "Karthik", "karthik.staff@campusone.local", "9840100010", "Computer Science Lecturer"),
                ("EMP-IND-011", "Vijay", "vijay.staff@campusone.local", "9840100011", "Commerce & Accountancy Teacher"),
                ("EMP-IND-012", "Ramesh", "ramesh.staff@campusone.local", "9840100012", "Humanities & Economics Teacher")
            };

            var teachersByName = new Dictionary<string, Teacher>(StringComparer.OrdinalIgnoreCase);
            foreach (var td in teacherDefs)
            {
                var t = await context.Teachers.FirstOrDefaultAsync(x => x.Email == td.Email);
                if (t == null)
                {
                    t = new Teacher
                    {
                        EmployeeNumber = td.EmpNo,
                        FullName = td.Name,
                        Email = td.Email,
                        Mobile = td.Mobile,
                        Designation = td.Designation,
                        JoiningDate = new DateTime(2024, 6, 1),
                        IsActive = true,
                        IsDemoData = true
                    };
                    context.Teachers.Add(t);
                    await context.SaveChangesAsync();
                }
                teachersByName[td.Name] = t;
            }

            // Also grab seeded login teacher@campusone.local if present
            var loginTeacher = await context.Teachers.FirstOrDefaultAsync(t => t.Email == "teacher@campusone.local");

            // 3. Subjects for 1st to 10th Standard (minimum 5 subjects per standard)
            var primaryMiddleSubjects = new (string BaseName, string Prefix)[]
            {
                ("Tamil", "TAM"),
                ("English", "ENG"),
                ("Mathematics", "MAT"),
                ("Science", "SCI"),
                ("Social Science", "SOC")
            };

            var subjectsByClassAndName = new Dictionary<(int ClassId, string Name), Subject>();
            for (int std = 1; std <= 10; std++)
            {
                var cls = standardsByOrder[std];
                foreach (var (baseName, prefix) in primaryMiddleSubjects)
                {
                    var subName = $"{baseName} {std}";
                    var existingSub = await context.Subjects
                        .FirstOrDefaultAsync(s => s.AcademicClassId == cls.Id && s.Name == subName);
                    if (existingSub == null)
                    {
                        existingSub = new Subject
                        {
                            Name = subName,
                            SubjectCode = $"{prefix}-{std}",
                            AcademicClassId = cls.Id,
                            IsActive = true,
                            IsDemoData = true
                        };
                        context.Subjects.Add(existingSub);
                        await context.SaveChangesAsync();
                    }
                    subjectsByClassAndName[(cls.Id, subName)] = existingSub;
                }
            }

            // 4. Sections A, B, C for Standards 1st to 10th + Class Teacher Assignments
            var explicitClassTeachers = new Dictionary<(int Std, string Sec), string>
            {
                [(1, "A")] = "Kavitha",
                [(1, "B")] = "Meena",
                [(2, "A")] = "Priya",
                [(2, "B")] = "Anitha",
                [(5, "A")] = "Divya",
                [(10, "A")] = "Revathi"
            };
            var rotationNames = new[] { "Kavitha", "Meena", "Priya", "Anitha", "Divya", "Revathi", "Lakshmi", "Suresh", "Aravind", "Karthik", "Vijay", "Ramesh" };
            var sectionsLookup = new Dictionary<(int ClassId, int? GroupId, string Name), Section>();
            var sectionNames = new[] { "A", "B", "C" };

            int rotIdx = 0;
            for (int std = 1; std <= 10; std++)
            {
                var cls = standardsByOrder[std];
                foreach (var secName in sectionNames)
                {
                    var ctName = explicitClassTeachers.TryGetValue((std, secName), out var explicitName)
                        ? explicitName
                        : rotationNames[rotIdx++ % rotationNames.Length];
                    var ctId = teachersByName[ctName].Id;

                    var sec = await context.Sections
                        .FirstOrDefaultAsync(s => s.AcademicClassId == cls.Id && s.AcademicGroupId == null && s.Name == secName);
                    if (sec == null)
                    {
                        sec = new Section
                        {
                            Name = secName,
                            AcademicClassId = cls.Id,
                            AcademicGroupId = null,
                            ClassTeacherId = ctId,
                            IsActive = true,
                            IsDemoData = true
                        };
                        context.Sections.Add(sec);
                        await context.SaveChangesAsync();
                    }
                    else if (sec.ClassTeacherId == null && sec.IsDemoData)
                    {
                        sec.ClassTeacherId = ctId;
                        await context.SaveChangesAsync();
                    }
                    sectionsLookup[(cls.Id, null, secName)] = sec;
                }
            }

            // 5. Higher Secondary (11th & 12th Standard) Subjects, Streams/Groups, GroupSubjects, & Stream Sections
            var hsSubjectsPool = new (string BaseName, string Prefix)[]
            {
                ("Tamil", "TAM"),
                ("English", "ENG"),
                ("Mathematics", "MAT"),
                ("Physics", "PHY"),
                ("Chemistry", "CHM"),
                ("Biology", "BIO"),
                ("Computer Science", "CSC"),
                ("Accountancy", "ACC"),
                ("Commerce", "COM"),
                ("Economics", "ECO"),
                ("Computer Applications", "CAP"),
                ("History", "HIS"),
                ("Geography", "GEO"),
                ("Political Science", "POL")
            };

            var hsGroupSpecs = new (string GroupName, string Code, string[] Subjects, string[] Sections, string ClassTeacherName)[]
            {
                ("Maths-Biology", "MB", new[] { "Tamil", "English", "Mathematics", "Physics", "Chemistry", "Biology" }, new[] { "A" }, "Suresh"),
                ("Maths-Computer Science", "MCS", new[] { "Tamil", "English", "Mathematics", "Physics", "Chemistry", "Computer Science" }, new[] { "A" }, "Karthik"),
                ("Commerce", "COM", new[] { "Tamil", "English", "Accountancy", "Commerce", "Economics", "Computer Applications" }, new[] { "A", "B" }, "Vijay"),
                ("Humanities / Arts", "HUM", new[] { "Tamil", "English", "History", "Economics", "Geography", "Political Science" }, new[] { "A" }, "Ramesh")
            };

            var groupsLookup = new Dictionary<(int ClassId, string Name), AcademicGroup>();
            foreach (int std in new[] { 11, 12 })
            {
                var cls = standardsByOrder[std];
                foreach (var (baseName, prefix) in hsSubjectsPool)
                {
                    var subName = $"{baseName} {std}";
                    var existingSub = await context.Subjects
                        .FirstOrDefaultAsync(s => s.AcademicClassId == cls.Id && s.Name == subName);
                    if (existingSub == null)
                    {
                        existingSub = new Subject
                        {
                            Name = subName,
                            SubjectCode = $"{prefix}-{std}",
                            AcademicClassId = cls.Id,
                            IsActive = true,
                            IsDemoData = true
                        };
                        context.Subjects.Add(existingSub);
                        await context.SaveChangesAsync();
                    }
                    subjectsByClassAndName[(cls.Id, subName)] = existingSub;
                }

                foreach (var (gName, gCode, gSubjects, gSections, gTeacherName) in hsGroupSpecs)
                {
                    var grp = await context.AcademicGroups
                        .FirstOrDefaultAsync(g => g.AcademicClassId == cls.Id && g.AcademicYearId == currentYear.Id && g.Name == gName);
                    if (grp == null)
                    {
                        grp = new AcademicGroup
                        {
                            Name = gName,
                            Code = $"{gCode}-{std}",
                            AcademicYearId = currentYear.Id,
                            AcademicClassId = cls.Id,
                            IsActive = true,
                            IsDemoData = true
                        };
                        context.AcademicGroups.Add(grp);
                        await context.SaveChangesAsync();
                    }
                    groupsLookup[(cls.Id, gName)] = grp;

                    foreach (var sBase in gSubjects)
                    {
                        var subEntity = subjectsByClassAndName[(cls.Id, $"{sBase} {std}")];
                        var linked = await context.AcademicGroupSubjects
                            .AnyAsync(ags => ags.AcademicGroupId == grp.Id && ags.SubjectId == subEntity.Id);
                        if (!linked)
                        {
                            context.AcademicGroupSubjects.Add(new AcademicGroupSubject
                            {
                                AcademicGroupId = grp.Id,
                                SubjectId = subEntity.Id
                            });
                            await context.SaveChangesAsync();
                        }
                    }

                    foreach (var secName in gSections)
                    {
                        var sec = await context.Sections
                            .FirstOrDefaultAsync(s => s.AcademicClassId == cls.Id && s.AcademicGroupId == grp.Id && s.Name == secName);
                        if (sec == null)
                        {
                            sec = new Section
                            {
                                Name = secName,
                                AcademicClassId = cls.Id,
                                AcademicGroupId = grp.Id,
                                ClassTeacherId = teachersByName[gTeacherName].Id,
                                IsActive = true,
                                IsDemoData = true
                            };
                            context.Sections.Add(sec);
                            await context.SaveChangesAsync();
                        }
                        sectionsLookup[(cls.Id, grp.Id, secName)] = sec;
                    }
                }
            }

            // 6. Sample Subject Teacher Assignments (1st, 2nd, 5th, 10th, 11th, 12th)
            async Task EnsureSubjectTeacherAsync(int teacherId, int classId, int? groupId, int? sectionId, int subjectId)
            {
                var exists = await context.TeacherAssignments.AnyAsync(ta =>
                    ta.TeacherId == teacherId &&
                    ta.AcademicYearId == currentYear.Id &&
                    ta.AcademicClassId == classId &&
                    ta.AcademicGroupId == groupId &&
                    ta.SectionId == sectionId &&
                    ta.SubjectId == subjectId);
                if (!exists)
                {
                    context.TeacherAssignments.Add(new TeacherAssignment
                    {
                        TeacherId = teacherId,
                        AcademicYearId = currentYear.Id,
                        AcademicClassId = classId,
                        AcademicGroupId = groupId,
                        SectionId = sectionId,
                        SubjectId = subjectId
                    });
                    await context.SaveChangesAsync();
                }
            }

            var std1Cls = standardsByOrder[1];
            var std1SecA = sectionsLookup[(std1Cls.Id, null, "A")];
            var std10Cls = standardsByOrder[10];
            var std10SecA = sectionsLookup[(std10Cls.Id, null, "A")];

            await EnsureSubjectTeacherAsync(teachersByName["Lakshmi"].Id, std1Cls.Id, null, std1SecA.Id, subjectsByClassAndName[(std1Cls.Id, "Tamil 1")].Id);
            await EnsureSubjectTeacherAsync(teachersByName["Meena"].Id, std1Cls.Id, null, std1SecA.Id, subjectsByClassAndName[(std1Cls.Id, "English 1")].Id);
            await EnsureSubjectTeacherAsync(teachersByName["Priya"].Id, std1Cls.Id, null, std1SecA.Id, subjectsByClassAndName[(std1Cls.Id, "Mathematics 1")].Id);
            await EnsureSubjectTeacherAsync(teachersByName["Anitha"].Id, std1Cls.Id, null, std1SecA.Id, subjectsByClassAndName[(std1Cls.Id, "Science 1")].Id);
            await EnsureSubjectTeacherAsync(teachersByName["Kavitha"].Id, std1Cls.Id, null, std1SecA.Id, subjectsByClassAndName[(std1Cls.Id, "Social Science 1")].Id);

            await EnsureSubjectTeacherAsync(teachersByName["Lakshmi"].Id, std10Cls.Id, null, std10SecA.Id, subjectsByClassAndName[(std10Cls.Id, "Tamil 10")].Id);
            await EnsureSubjectTeacherAsync(teachersByName["Meena"].Id, std10Cls.Id, null, std10SecA.Id, subjectsByClassAndName[(std10Cls.Id, "English 10")].Id);
            await EnsureSubjectTeacherAsync(teachersByName["Revathi"].Id, std10Cls.Id, null, std10SecA.Id, subjectsByClassAndName[(std10Cls.Id, "Mathematics 10")].Id);
            await EnsureSubjectTeacherAsync(teachersByName["Suresh"].Id, std10Cls.Id, null, std10SecA.Id, subjectsByClassAndName[(std10Cls.Id, "Science 10")].Id);
            await EnsureSubjectTeacherAsync(teachersByName["Ramesh"].Id, std10Cls.Id, null, std10SecA.Id, subjectsByClassAndName[(std10Cls.Id, "Social Science 10")].Id);

            // Also link seeded teacher@campusone.local to 1st A Mathematics & 10th A Science for UAT
            if (loginTeacher != null)
            {
                await EnsureSubjectTeacherAsync(loginTeacher.Id, std1Cls.Id, null, std1SecA.Id, subjectsByClassAndName[(std1Cls.Id, "Mathematics 1")].Id);
                await EnsureSubjectTeacherAsync(loginTeacher.Id, std10Cls.Id, null, std10SecA.Id, subjectsByClassAndName[(std10Cls.Id, "Science 10")].Id);
            }

            // Higher Secondary Subject Teachers
            var std11Cls = standardsByOrder[11];
            var grp11Mb = groupsLookup[(std11Cls.Id, "Maths-Biology")];
            var sec11MbA = sectionsLookup[(std11Cls.Id, grp11Mb.Id, "A")];
            await EnsureSubjectTeacherAsync(teachersByName["Suresh"].Id, std11Cls.Id, grp11Mb.Id, sec11MbA.Id, subjectsByClassAndName[(std11Cls.Id, "Physics 11")].Id);
            await EnsureSubjectTeacherAsync(teachersByName["Aravind"].Id, std11Cls.Id, grp11Mb.Id, sec11MbA.Id, subjectsByClassAndName[(std11Cls.Id, "Chemistry 11")].Id);
            await EnsureSubjectTeacherAsync(teachersByName["Divya"].Id, std11Cls.Id, grp11Mb.Id, sec11MbA.Id, subjectsByClassAndName[(std11Cls.Id, "Biology 11")].Id);
            await EnsureSubjectTeacherAsync(teachersByName["Revathi"].Id, std11Cls.Id, grp11Mb.Id, sec11MbA.Id, subjectsByClassAndName[(std11Cls.Id, "Mathematics 11")].Id);

            var grp11Mcs = groupsLookup[(std11Cls.Id, "Maths-Computer Science")];
            var sec11McsA = sectionsLookup[(std11Cls.Id, grp11Mcs.Id, "A")];
            await EnsureSubjectTeacherAsync(teachersByName["Karthik"].Id, std11Cls.Id, grp11Mcs.Id, sec11McsA.Id, subjectsByClassAndName[(std11Cls.Id, "Computer Science 11")].Id);

            // 7. Realistic Parents & Students
            var parentDefs = new (string FullName, string Email, string Mobile, string Occupation)[]
            {
                ("Rajesh Kumar", "rajesh.kumar@campusone.local", "9840200001", "Software Engineer"),
                ("Lakshmi Devi", "lakshmi.devi@campusone.local", "9840200002", "Bank Manager"),
                ("Suresh Kumar", "suresh.kumar@campusone.local", "9840200003", "Business Owner"),
                ("Meena Raj", "meena.raj@campusone.local", "9840200004", "Chartered Accountant"),
                ("Anand Kumar", "anand.kumar@campusone.local", "9840200005", "Civil Engineer"),
                ("Geetha", "geetha.parent@campusone.local", "9840200006", "Physician"),
                ("Saravanan", "saravanan.parent@campusone.local", "9840200007", "Architect"),
                ("Priya Raj", "priya.raj@campusone.local", "9840200008", "Professor")
            };

            var parentsByEmail = new Dictionary<string, Parent>(StringComparer.OrdinalIgnoreCase);
            foreach (var pd in parentDefs)
            {
                var p = await context.Parents.FirstOrDefaultAsync(x => x.Email == pd.Email);
                if (p == null)
                {
                    p = new Parent
                    {
                        FullName = pd.FullName,
                        Email = pd.Email,
                        Mobile = pd.Mobile,
                        Occupation = pd.Occupation,
                        IsActive = true,
                        IsDemoData = true
                    };
                    context.Parents.Add(p);
                    await context.SaveChangesAsync();
                }
                parentsByEmail[pd.Email] = p;
            }

            var loginParent = await context.Parents.FirstOrDefaultAsync(p => p.Email == "parent@campusone.local");

            var studentDefs = new (string AdmNo, string First, string Last, string Gender, DateTime Dob, int Std, string? GroupName, string SecName, string ParentEmail, string Rel, bool LinkLoginParent)[]
            {
                ("IND-2026-0001", "Riya", "Sharma", "Female", new DateTime(2020, 4, 12), 1, null, "A", "rajesh.kumar@campusone.local", "Father", false),
                ("IND-2026-0002", "Ananya", "Kumar", "Female", new DateTime(2020, 7, 21), 1, null, "A", "rajesh.kumar@campusone.local", "Father", true),
                ("IND-2026-0003", "Arjun", "Kumar", "Male", new DateTime(2019, 3, 18), 2, null, "A", "lakshmi.devi@campusone.local", "Mother", false),
                ("IND-2026-0004", "Rahul", "Raj", "Male", new DateTime(2016, 11, 5), 5, null, "A", "meena.raj@campusone.local", "Mother", false),
                ("IND-2026-0005", "Priya", "Devi", "Female", new DateTime(2011, 8, 14), 10, null, "A", "suresh.kumar@campusone.local", "Father", true),
                ("IND-2026-0006", "Nithya", "S", "Female", new DateTime(2011, 2, 27), 10, null, "A", "geetha.parent@campusone.local", "Mother", false),
                ("IND-2026-0007", "Sanjay", "Kumar", "Male", new DateTime(2010, 6, 9), 11, "Maths-Biology", "A", "anand.kumar@campusone.local", "Father", false),
                ("IND-2026-0008", "Harini", "R", "Female", new DateTime(2010, 9, 3), 11, "Maths-Computer Science", "A", "saravanan.parent@campusone.local", "Father", false),
                ("IND-2026-0009", "Kavin", "Raj", "Male", new DateTime(2010, 12, 19), 11, "Commerce", "A", "priya.raj@campusone.local", "Mother", false),
                ("IND-2026-0010", "Divya", "M", "Female", new DateTime(2009, 5, 22), 12, "Maths-Biology", "A", "lakshmi.devi@campusone.local", "Mother", false),
                ("IND-2026-0011", "Akash", "S", "Male", new DateTime(2009, 10, 8), 12, "Commerce", "B", "meena.raj@campusone.local", "Mother", false)
            };

            foreach (var sd in studentDefs)
            {
                var cls = standardsByOrder[sd.Std];
                int? grpId = sd.GroupName != null ? groupsLookup[(cls.Id, sd.GroupName)].Id : null;
                var sec = sectionsLookup[(cls.Id, grpId, sd.SecName)];

                var st = await context.Students.FirstOrDefaultAsync(s => s.AdmissionNumber == sd.AdmNo);
                if (st == null)
                {
                    st = new Student
                    {
                        AdmissionId = null,
                        AdmissionNumber = sd.AdmNo,
                        FirstName = sd.First,
                        LastName = sd.Last,
                        DateOfBirth = sd.Dob,
                        Gender = sd.Gender,
                        AcademicClassId = cls.Id,
                        AcademicGroupId = grpId,
                        SectionId = sec.Id,
                        EnrollmentDate = new DateTime(2026, 6, 1),
                        IsActive = true,
                        IsDemoData = true
                    };
                    context.Students.Add(st);
                    await context.SaveChangesAsync();
                }

                var primaryParent = parentsByEmail[sd.ParentEmail];
                if (!await context.StudentParents.AnyAsync(sp => sp.StudentId == st.Id && sp.ParentId == primaryParent.Id))
                {
                    context.StudentParents.Add(new StudentParent
                    {
                        StudentId = st.Id,
                        ParentId = primaryParent.Id,
                        Relationship = sd.Rel,
                        IsPrimaryGuardian = true
                    });
                    await context.SaveChangesAsync();
                }

                if (sd.LinkLoginParent && loginParent != null)
                {
                    var alreadyLinked = await context.StudentParents.AnyAsync(sp => sp.StudentId == st.Id && sp.ParentId == loginParent.Id);
                    if (!alreadyLinked)
                    {
                        context.StudentParents.Add(new StudentParent
                        {
                            StudentId = st.Id,
                            ParentId = loginParent.Id,
                            Relationship = "Guardian",
                            IsPrimaryGuardian = false
                        });
                        await context.SaveChangesAsync();
                    }
                }
            }

            // 8. Sample Timetable Entries for 1st Standard A & 10th Standard A (conflict-free, idempotent)
            var ttSamples = new (int Std, int? GrpId, string Sec, string SubName, string TeacherKey, string Day, int Period, TimeSpan Start, TimeSpan End, string Room)[]
            {
                (1, null, "A", "Tamil 1", "Lakshmi", "Monday", 1, new TimeSpan(9, 0, 0), new TimeSpan(9, 45, 0), "1A-101"),
                (1, null, "A", "English 1", "Meena", "Monday", 2, new TimeSpan(9, 45, 0), new TimeSpan(10, 30, 0), "1A-101"),
                (1, null, "A", "Mathematics 1", "LOGIN_TEACHER", "Monday", 3, new TimeSpan(10, 45, 0), new TimeSpan(11, 30, 0), "1A-101"),
                (10, null, "A", "Science 10", "LOGIN_TEACHER", "Tuesday", 1, new TimeSpan(9, 0, 0), new TimeSpan(9, 45, 0), "10A-201"),
                (10, null, "A", "Mathematics 10", "Revathi", "Tuesday", 2, new TimeSpan(9, 45, 0), new TimeSpan(10, 30, 0), "10A-201")
            };

            foreach (var tsItem in ttSamples)
            {
                var cls = standardsByOrder[tsItem.Std];
                var sec = sectionsLookup[(cls.Id, tsItem.GrpId, tsItem.Sec)];
                var sub = subjectsByClassAndName[(cls.Id, tsItem.SubName)];
                var tId = tsItem.TeacherKey == "LOGIN_TEACHER"
                    ? (loginTeacher?.Id ?? teachersByName["Priya"].Id)
                    : teachersByName[tsItem.TeacherKey].Id;

                var slotExists = await context.Timetables.AnyAsync(t =>
                    t.AcademicClassId == cls.Id &&
                    t.SectionId == sec.Id &&
                    t.DayOfWeek == tsItem.Day &&
                    t.StartTime == tsItem.Start);
                if (!slotExists)
                {
                    context.Timetables.Add(new Timetable
                    {
                        AcademicClassId = cls.Id,
                        AcademicGroupId = tsItem.GrpId,
                        SectionId = sec.Id,
                        SubjectId = sub.Id,
                        TeacherId = tId,
                        DayOfWeek = tsItem.Day,
                        PeriodNumber = tsItem.Period,
                        StartTime = tsItem.Start,
                        EndTime = tsItem.End,
                        RoomNumber = tsItem.Room
                    });
                    await context.SaveChangesAsync();
                }
            }

            logger.LogInformation("Indian school structure (1st-12th Standard, streams, sections, subjects, teachers, students) verified.");
        }
    }
}
