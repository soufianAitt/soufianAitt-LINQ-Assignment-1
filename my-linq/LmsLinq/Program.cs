using LmsLinq;
using LmsLinq.Data;
using LmsLinq.Models;

var db = LmsDb.CreateSeeded(seed: 42);

// Shared constants used by several requests
const string currentTermCode = "2026-SPRING";
const string lastSpringTermCode = "2025-SPRING";

// Q01 Students admitted in 2025 not logged in for 30 days (or never), longest-inactive first
Console.WriteLine(" Q01 ");
{
    var today = new DateTime(2026, 3, 15);
    var inactiveSince = today.AddDays(-30);

    var inactiveStudentsMethod = db.StudentList
        .Where(student => student.AdmissionDate.Year == 2025)
        .Where(student => student.User != null)
        .Where(student => student.User.LastLoginAtUtc == null
                       || student.User.LastLoginAtUtc <= inactiveSince)
        .OrderBy(student => student.User.LastLoginAtUtc ?? DateTime.MinValue)
        .ThenBy(student => student.StudentNumber)
        .Select(student => new
        {
            student.StudentNumber,
            FullName = student.User.FirstName + " " + student.User.LastName,
            LastLogin = student.User.LastLoginAtUtc
        })
        .ToList();

    var inactiveStudentsQuery =
        (from student in db.StudentList
         where student.AdmissionDate.Year == 2025
         where student.User != null
         let lastLogin = student.User.LastLoginAtUtc
         where lastLogin == null || lastLogin <= inactiveSince
         orderby lastLogin ?? DateTime.MinValue, student.StudentNumber
         select new
         {
             student.StudentNumber,
             FullName = student.User.FirstName + " " + student.User.LastName,
             LastLogin = lastLogin
         })
        .ToList();

    Console.WriteLine("-- method syntax --");
    foreach (var student in inactiveStudentsMethod)
        Console.WriteLine($"{student.StudentNumber} {student.FullName} last login: {student.LastLogin?.ToString("yyyy-MM-dd") ?? "never"}");

    Console.WriteLine("-- query syntax --");
    foreach (var student in inactiveStudentsQuery)
        Console.WriteLine($"{student.StudentNumber} {student.FullName} last login: {student.LastLogin?.ToString("yyyy-MM-dd") ?? "never"}");

    var sameResult = inactiveStudentsMethod.Count == inactiveStudentsQuery.Count
        && !inactiveStudentsMethod.Where((row, index) => !row.Equals(inactiveStudentsQuery[index])).Any();
    Console.WriteLine($"Same result: {sameResult}");
}

// Q02 Lesson plan of the first module of CS101 with minutes and module total
Console.WriteLine();
Console.WriteLine(" Q02 ");
{
    // Method syntax
    var firstModuleMethod = db.CourseModuleList
        .Where(module => module.Course.Code == "CS101")
        .OrderBy(module => module.SortOrder)
        .First();

    var lessonsMethod = firstModuleMethod.Lessons
        .OrderBy(lesson => lesson.SortOrder)
        .Select(lesson => new { lesson.SortOrder, lesson.Title, Minutes = (int)(lesson.EstimatedMinutes ?? 0) })
        .ToList();

    var totalMinutesMethod = lessonsMethod.Sum(lesson => lesson.Minutes);

    // Query syntax
    var firstModuleQuery =
        (from module in db.CourseModuleList
         where module.Course.Code == "CS101"
         orderby module.SortOrder
         select module)
        .First();

    var lessonsQuery =
        (from lesson in firstModuleQuery.Lessons
         orderby lesson.SortOrder
         select new { lesson.SortOrder, lesson.Title, Minutes = (int)(lesson.EstimatedMinutes ?? 0) })
        .ToList();

    var totalMinutesQuery = (from lesson in lessonsQuery select lesson.Minutes).Sum();

    Console.WriteLine("-- method syntax --");
    foreach (var lesson in lessonsMethod)
        Console.WriteLine($"{lesson.SortOrder}. {lesson.Title} ({lesson.Minutes} min)");
    Console.WriteLine($"{firstModuleMethod.Title}: {lessonsMethod.Count} lessons, total {totalMinutesMethod} min");

    Console.WriteLine("-- query syntax --");
    foreach (var lesson in lessonsQuery)
        Console.WriteLine($"{lesson.SortOrder}. {lesson.Title} ({lesson.Minutes} min)");
    Console.WriteLine($"{firstModuleQuery.Title}: {lessonsQuery.Count} lessons, total {totalMinutesQuery} min");

    var sameResult = totalMinutesMethod == totalMinutesQuery
        && lessonsMethod.Count == lessonsQuery.Count
        && !lessonsMethod.Where((lesson, index) => !lesson.Equals(lessonsQuery[index])).Any();
    Console.WriteLine($"Same result: {sameResult}");
}

// Q03 2026-SPRING sections with zero students
Console.WriteLine();
Console.WriteLine(" Q03 ");
{
    var emptySections = db.SectionList
        .Where(section => section.Term.TermCode == currentTermCode)
        .Where(section => !section.Enrollments.Any())
        .OrderBy(section => section.SectionCode)
        .Select(section => new { section.SectionCode, section.Course.Title, section.Capacity });

    foreach (var section in emptySections)
        Console.WriteLine($"{section.SectionCode} {section.Title} (capacity {section.Capacity})");
}

// Q04 5 most senior SE instructors with hire date and title
Console.WriteLine();
Console.WriteLine(" Q04 ");
{
    var seniorInstructors = db.InstructorList
        .Where(instructor => instructor.Department.Code == "SE")
        .OrderBy(instructor => instructor.HireDate)
        .Take(5)
        .Select(instructor => new
        {
            instructor.HireDate,
            FullName = instructor.User.FirstName + " " + instructor.User.LastName,
            Title = instructor.AcademicTitle ?? "(no title)"
        });

    foreach (var instructor in seniorInstructors)
        Console.WriteLine($"{instructor.HireDate:yyyy-MM-dd} {instructor.FullName}, {instructor.Title}");
}

// Q05 "My week" for S202500108, Sunday to Friday then start time
Console.WriteLine();
Console.WriteLine(" Q05 ");
{
    const string weekOrder = "SMTWRF";

    var myWeek = db.EnrollmentList
        .Where(enrollment => enrollment.Student.StudentNumber == "S202500108")
        .Where(enrollment => enrollment.EnrollmentStatus.Code == "ENROLLED")
        .Where(enrollment => enrollment.Section.Term.TermCode == currentTermCode)
        .SelectMany(enrollment => enrollment.Section.MeetingSlots,
                    (enrollment, slot) => new
                    {
                        slot.DayCode,
                        slot.StartTime,
                        slot.EndTime,
                        enrollment.Section.Course.Code,
                        enrollment.Section.Course.Title,
                        Room = enrollment.Section.Location ?? "TBD"
                    })
        .OrderBy(meeting => weekOrder.IndexOf(meeting.DayCode))
        .ThenBy(meeting => meeting.StartTime);

    foreach (var meeting in myWeek)
        Console.WriteLine($"{meeting.DayCode} {meeting.StartTime:HH:mm}-{meeting.EndTime:HH:mm} {meeting.Code} {meeting.Title} @ {meeting.Room}");
}

// Q06 Dashboard of EMP-2015-1000: enrolled / capacity, fill %, waitlist, fullest first
Console.WriteLine();
Console.WriteLine(" Q06 ");
{
    var today = new DateTime(2026, 3, 15);
    var todayDate = DateOnly.FromDateTime(today);

    var currentTerm = db.AcademicTermList
        .First(term => term.StartDate <= todayDate && term.EndDate >= todayDate);

    var dashboard = db.SectionList
        .Where(section => section.TermId == currentTerm.Id)
        .Where(section => section.Instructors
            .Any(assignment => assignment.Instructor.EmployeeNumber == "EMP-2015-1000"))
        .Select(section => new
        {
            section.SectionCode,
            section.Capacity,
            Enrolled = section.Enrollments
                .Where(enrollment => enrollment.EnrollmentStatus.Code == "ENROLLED")
                .Sum(enrollment => 1),
            Waitlist = section.Enrollments
                .Where(enrollment => enrollment.EnrollmentStatus.Code == "WAITLIST")
                .Sum(enrollment => 1)
        })
        .Select(section => new
        {
            section.SectionCode,
            section.Capacity,
            section.Enrolled,
            section.Waitlist,
            FillPercent = section.Capacity == 0 ? 0 : section.Enrolled * 100.0 / section.Capacity
        })
        .OrderByDescending(section => section.FillPercent)
        .ThenBy(section => section.SectionCode);

    foreach (var section in dashboard)
        Console.WriteLine($"{section.SectionCode} {section.Enrolled}/{section.Capacity} ({section.FillPercent:0}%) waitlist {section.Waitlist}");
}

// Q07 Total collected and largest payment per payment method, best first
Console.WriteLine();
Console.WriteLine(" Q07 ");
{
    var revenueByMethod = db.PaymentMethodList
        .Select(method => new
        {
            method.Name,
            Total = method.Payments.Sum(payment => payment.Amount),
            Largest = method.Payments.Select(payment => (decimal?)payment.Amount).Max() ?? 0m
        })
        .OrderByDescending(method => method.Total);

    foreach (var method in revenueByMethod)
        Console.WriteLine($"{method.Name} {method.Total:N0} EGP largest {method.Largest:N0}");
}

// Q08 Instructors with no section this term
Console.WriteLine();
Console.WriteLine(" Q08 ");
{
    var freeInstructors = db.InstructorList
        .Where(instructor => !instructor.SectionAssignments
            .Any(assignment => assignment.Section.Term.TermCode == currentTermCode))
        .Select(instructor => new
        {
            DepartmentCode = instructor.Department.Code,
            FullName = instructor.User.FirstName + " " + instructor.User.LastName,
            Title = instructor.AcademicTitle ?? "(no title)"
        });

    foreach (var instructor in freeInstructors)
        Console.WriteLine($"{instructor.DepartmentCode} {instructor.FullName} ({instructor.Title})");
}

// Q09 Search "data", Courses tab shows only courses
Console.WriteLine();
Console.WriteLine(" Q09 ");
{
    const string searchTerm = "data";

    var resultSources = new IEnumerable<object>[]
    {
        db.CourseList.Where(course => course.Title.Contains(searchTerm, StringComparison.OrdinalIgnoreCase)),
        db.ProgramList.Where(program => program.Name.Contains(searchTerm, StringComparison.OrdinalIgnoreCase)),
        db.DepartmentList.Where(department => department.Name.Contains(searchTerm, StringComparison.OrdinalIgnoreCase))
    };

    var searchResults = resultSources
        .SelectMany(source => source)
        .ToList();

    var coursesTab = searchResults
        .OfType<Course>()
        .OrderBy(course => course.Code);

    Console.WriteLine($"{searchResults.Count} results; Courses tab:");
    foreach (var course in coursesTab)
        Console.WriteLine($"{course.Code} {course.Title}");
}

// Q10 Next waitlisted student to promote for each 2026-SPRING section with free seats
Console.WriteLine();
Console.WriteLine(" Q10 ");
{
    var promotions = db.SectionList
        .Where(section => section.Term.TermCode == currentTermCode)
        .Where(section => section.Enrollments
            .Where(enrollment => enrollment.EnrollmentStatus.Code == "ENROLLED")
            .Sum(enrollment => 1) < section.Capacity)
        .Select(section => new
        {
            section.SectionCode,
            section.CourseId,
            NextInLine = section.Enrollments
                .Where(enrollment => enrollment.EnrollmentStatus.Code == "WAITLIST")
                .OrderBy(enrollment => enrollment.WaitlistPosition ?? int.MaxValue)
                .FirstOrDefault()
        })
        .Where(section => section.NextInLine != null)
        .OrderBy(section => section.CourseId)
        .ThenBy(section => section.SectionCode);

    foreach (var section in promotions)
        Console.WriteLine($"{section.SectionCode}: promote {section.NextInLine!.Student.StudentNumber} (waitlist #{section.NextInLine.WaitlistPosition?.ToString() ?? "?"})");
}

// Q11 Roster of CS101-T6-S1, page 2 (10 per page)
Console.WriteLine();
Console.WriteLine(" Q11 ");
{
    const int pageSize = 10;
    const int pageNumber = 2;

    var rosterPage = db.EnrollmentList
        .Where(enrollment => enrollment.Section.SectionCode == "CS101-T6-S1")
        .Where(enrollment => enrollment.EnrollmentStatus.Code == "ENROLLED")
        .Select(enrollment => enrollment.Student.User)
        .OrderBy(user => user.LastName)
        .ThenBy(user => user.FirstName)
        .Skip((pageNumber - 1) * pageSize)
        .Take(pageSize)
        .Select(user => user.LastName + ", " + user.FirstName);

    Console.WriteLine(string.Join(" | ", rosterPage));
}

// Q12 Invoice INV-2026-SPRING-S202100014: lines, paid, remaining
Console.WriteLine();
Console.WriteLine(" Q12 ");
{
    var invoice = db.InvoiceList
        .Where(invoice => invoice.InvoiceNumber == "INV-2026-SPRING-S202100014")
        .Select(invoice => new
        {
            Lines = invoice.Items
                .OrderBy(item => item.ItemType)
                .Select(item => new { item.Description, Amount = item.LineAmount ?? item.Quantity * item.UnitPrice })
                .ToList(),
            invoice.TotalAmount,
            invoice.PaidAmount
        })
        .FirstOrDefault();

    if (invoice is null)
    {
        Console.WriteLine("Invoice not found");
    }
    else
    {
        foreach (var line in invoice.Lines)
            Console.WriteLine($"{line.Description} {line.Amount}");
        Console.WriteLine($"Total {invoice.TotalAmount} Paid {invoice.PaidAmount} Remaining {invoice.TotalAmount - invoice.PaidAmount}");
    }
}

// Q13 Emails of students with an unpaid invoice, in batches of 100
Console.WriteLine();
Console.WriteLine(" Q13 ");
{
    const int batchSize = 100;

    var recipients = db.StudentList
        .Where(student => student.Invoices.Any(invoice => invoice.PaidAmount < invoice.TotalAmount))
        .Select(student => student.User.Email)
        .OrderBy(email => email)
        .ToList();

    for (var batchStart = 0; batchStart < recipients.Count; batchStart += batchSize)
    {
        var batch = recipients
            .Skip(batchStart)
            .Take(batchSize)
            .ToList();

        Console.WriteLine($"batch of {batch.Count}: {batch.First()} .. {batch.Last()}");
    }
}

// Q14 Courses S202400059 can register next
Console.WriteLine();
Console.WriteLine(" Q14 ");
{
    var student = db.StudentList.First(student => student.StudentNumber == "S202400059");

    var program = student.Memberships
        .Where(membership => membership.IsActive && !membership.IsDeleted)
        .Select(membership => membership.Program)
        .First();

    // A course is passed when one of the student's final scores reached its passing score
    var passedCourses = db.CourseList
        .Where(course => student.Enrollments.Any(enrollment =>
            enrollment.Section.CourseId == course.Id
            && enrollment.FinalScore >= course.PassingScore))
        .ToList();

    var eligibleCourses = program.ProgramCourses
        .Select(programCourse => programCourse.Course)
        .Where(course => course.IsActive)
        .Where(course => !passedCourses.Contains(course))
        .Where(course => course.Prerequisites.All(prerequisite =>
            student.Enrollments.Any(enrollment =>
                enrollment.Section.CourseId == prerequisite.PrerequisiteCourseId
                && enrollment.FinalScore >= prerequisite.MinimumGradePercent)))
        .OrderBy(course => course.Code)
        .Select(course => course.Code);

    Console.WriteLine($"{program.Code}, passed {passedCourses.Count} courses");
    Console.WriteLine(string.Join(", ", eligibleCourses));
}

// Q15 Probation students (GPA < 2.0) with an absence in a 2026-SPRING course
Console.WriteLine();
Console.WriteLine(" Q15 ");
{
    var probationAbsences = db.StudentList
        .Where(student => student.CurrentGpa != null && student.CurrentGpa < 2.0m)
        .SelectMany(student => db.CourseList
            .Where(course => student.Enrollments.Any(enrollment =>
                enrollment.Section.CourseId == course.Id
                && enrollment.EnrollmentStatus.Code == "ENROLLED"
                && enrollment.Section.Term.TermCode == currentTermCode
                && enrollment.AttendanceRecords.Any(record => !record.AttendanceStatus.CountsAsPresent))),
            (student, course) => new
            {
                student.StudentNumber,
                Gpa = student.CurrentGpa ?? 0m,
                course.Code
            });

    foreach (var row in probationAbsences)
        Console.WriteLine($"{row.StudentNumber} {row.Gpa:0.00} {row.Code}");
}

// Q16 Perfect attendance in 2025-SPRING (every session, never late)
Console.WriteLine();
Console.WriteLine(" Q16 ");
{
    var perfectAttendance = db.EnrollmentList
        .Where(enrollment => enrollment.Section.Term.TermCode == lastSpringTermCode)
        .Where(enrollment => enrollment.Section.AttendanceSessions.Any())
        .Where(enrollment => enrollment.AttendanceRecords.Count == enrollment.Section.AttendanceSessions.Count)
        .Where(enrollment => enrollment.AttendanceRecords.All(record =>
            record.AttendanceStatus != null
            && record.AttendanceStatus.CountsAsPresent      
            && record.AttendanceStatus.Code != "LATE"
            && record.MinutesLate == 0))
        .OrderBy(enrollment => enrollment.Section.CourseId)
        .Select(enrollment => new
        {
            enrollment.Student.StudentNumber,
            enrollment.Section.Course.Code,
            Sessions = enrollment.Section.AttendanceSessions.Count
        });

    foreach (var row in perfectAttendance)
        Console.WriteLine($"{row.StudentNumber} {row.Code} ({row.Sessions} sessions)");
}

// Q17 At-risk students: GPA < 2.0, enrolled this term, still owe money
Console.WriteLine();
Console.WriteLine(" Q17 ");
{
    var atRisk = db.StudentList
        .Where(student => student.CurrentGpa != null && student.CurrentGpa < 2.0m)
        .Where(student => student.Enrollments.Any(enrollment =>
            enrollment.EnrollmentStatus.Code == "ENROLLED"
            && enrollment.Section.Term.TermCode == currentTermCode))
        .Select(student => new
        {
            student.StudentNumber,
            Gpa = student.CurrentGpa ?? 0m,
            Debt = student.Invoices.Sum(invoice => invoice.TotalAmount - invoice.PaidAmount)
        })
        .Where(student => student.Debt > 0)
        .OrderBy(student => student.Gpa)
        .ThenByDescending(student => student.Debt);

    foreach (var student in atRisk)
        Console.WriteLine($"{student.StudentNumber} GPA {student.Gpa:0.00} owes {student.Debt}");
}

// Q18 5 hardest courses of 2025-SPRING by average final score
Console.WriteLine();
Console.WriteLine(" Q18 ");
{
    var hardestCourses = db.CourseList
        .Select(course => new
        {
            course.Code,
            Scores = course.Sections
                .Where(section => section.Term.TermCode == lastSpringTermCode)
                .SelectMany(section => section.Enrollments)
                .Where(enrollment => enrollment.FinalScore != null)
                .Select(enrollment => enrollment.FinalScore ?? 0m)
                .ToList()
        })
        .Where(course => course.Scores.Any())          
        .Select(course => new
        {
            course.Code,
            Average = course.Scores.Average(),
            Lowest = course.Scores.Min(),
            Highest = course.Scores.Max()
        })
        .OrderBy(course => course.Average)
        .Take(5);

    foreach (var course in hardestCourses)
        Console.WriteLine($"{course.Code} avg {course.Average:0.00} min {course.Lowest:0.00} max {course.Highest:0.00}");
}

// Q19 Transcript of S202300178 with credits earned and last term
Console.WriteLine();
Console.WriteLine(" Q19 ");
{
    var transcript = db.EnrollmentList
        .Where(enrollment => enrollment.Student.StudentNumber == "S202300178")
        .Where(enrollment => enrollment.FinalGrade != null)
        .OrderBy(enrollment => enrollment.Section.Term.StartDate)
        .ThenBy(enrollment => enrollment.Section.Course.Code)
        .Select(enrollment => new
        {
            enrollment.Section.Term.TermCode,
            enrollment.Section.Course.Code,
            Grade = enrollment.FinalGrade ?? "-",
            enrollment.Section.Course.CreditHours,
            Passed = enrollment.FinalScore >= enrollment.Section.Course.PassingScore
        })
        .ToList();

    foreach (var line in transcript)
        Console.WriteLine($"{line.TermCode} {line.Code} {line.Grade} {line.CreditHours:0.#}h");

    var creditsEarned = transcript
        .Where(line => line.Passed)
        .Sum(line => line.CreditHours);

    var lastTerm = transcript.LastOrDefault()?.TermCode ?? "none";

    Console.WriteLine($"Credits earned: {creditsEarned:0.#}h, last term studied: {lastTerm}");
}

// Q20 Courses that need an extra section next term
Console.WriteLine();
Console.WriteLine(" Q20 ");
{
    var coursesNeedingSection = db.CourseList
        .Select(course => new
        {
            course.Id,
            course.Code,
            TermSections = course.Sections
                .Where(section => section.Term.TermCode == currentTermCode)
                .ToList()
        })
        .Where(course => course.TermSections.Any())
        .Where(course => course.TermSections.All(section =>
            section.Enrollments
                .Where(enrollment => enrollment.EnrollmentStatus.Code == "ENROLLED")
                .Sum(enrollment => 1) * 100 >= section.Capacity * 80))
        .Where(course => course.TermSections.Any(section =>
            section.Enrollments.Any(enrollment => enrollment.EnrollmentStatus.Code == "WAITLIST")))
        .Select(course => new
        {
            course.Id,
            course.Code,
            SectionCount = course.TermSections.Count,
            Waiting = course.TermSections.Sum(section => section.Enrollments
                .Where(enrollment => enrollment.EnrollmentStatus.Code == "WAITLIST")
                .Sum(enrollment => 1))
        })
        .OrderByDescending(course => course.Waiting)
        .ThenBy(course => course.Id);

    foreach (var course in coursesNeedingSection)
        Console.WriteLine($"{course.Code}: {course.SectionCount} sections");
}
