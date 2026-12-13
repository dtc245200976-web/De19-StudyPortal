using Grpc.Core;
using StudyPortal.Grpc.Course;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddGrpc();

var app = builder.Build();
app.MapGrpcService<CourseGrpcService>();
app.MapGet("/", () => "CourseService gRPC is running on port 5102.");
app.Run();

public class CourseGrpcService : CourseGrpc.CourseGrpcBase
{
    private static readonly List<CourseReply> _courses =
    [
        new() { Id = "HP01", Code = "INT3306", Title = "Phát triển ứng dụng phân tán", Credits = 3, Semester = "2026-1" },
        new() { Id = "HP02", Code = "INT3202", Title = "Hệ quản trị cơ sở dữ liệu", Credits = 3, Semester = "2026-1" },
        new() { Id = "HP03", Code = "INT3401", Title = "Trí tuệ nhân tạo", Credits = 3, Semester = "2025-2" }
    ];

    private static readonly List<EnrollmentReply> _enrollments =
    [
        new() { Id = "ENR01", StudentId = "SV01", CourseId = "HP01", Semester = "2026-1", Status = "STUDYING", Score = 0 },
        new() { Id = "ENR02", StudentId = "SV01", CourseId = "HP02", Semester = "2026-1", Status = "PASSED", Score = 8.5 },
        new() { Id = "ENR03", StudentId = "SV02", CourseId = "HP01", Semester = "2026-1", Status = "STUDYING", Score = 0 },
        new() { Id = "ENR04", StudentId = "SV03", CourseId = "HP03", Semester = "2025-2", Status = "PASSED", Score = 9.0 }
    ];

    public override Task<GetCoursesResponse> GetCourses(GetCoursesRequest request, ServerCallContext context)
    {
        var query = _courses.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(request.Semester))
            query = query.Where(c => c.Semester.Equals(request.Semester.Trim(), StringComparison.OrdinalIgnoreCase));

        var response = new GetCoursesResponse();
        response.Courses.AddRange(query);
        return Task.FromResult(response);
    }

    public override Task<GetEnrollmentsResponse> GetEnrollments(GetEnrollmentsRequest request, ServerCallContext context)
    {
        var query = _enrollments.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(request.StudentId))
            query = query.Where(e => e.StudentId.Equals(request.StudentId.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(request.CourseId))
            query = query.Where(e => e.CourseId.Equals(request.CourseId.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(request.Semester))
            query = query.Where(e => e.Semester.Equals(request.Semester.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(e => e.Status.Equals(request.Status.Trim(), StringComparison.OrdinalIgnoreCase));

        var response = new GetEnrollmentsResponse();
        response.Enrollments.AddRange(query);
        return Task.FromResult(response);
    }

    public override Task<EnrollmentReply> UpdateEnrollmentStatus(UpdateEnrollmentRequest request, ServerCallContext context)
    {
        var enrollment = _enrollments.FirstOrDefault(e =>
            e.StudentId.Equals(request.StudentId, StringComparison.OrdinalIgnoreCase) &&
            e.CourseId.Equals(request.CourseId, StringComparison.OrdinalIgnoreCase) &&
            e.Semester.Equals(request.Semester, StringComparison.OrdinalIgnoreCase));

        if (enrollment is null)
            throw new RpcException(new Status(StatusCode.NotFound, "Không tìm thấy bản ghi đăng ký học phần tương ứng."));

        if (request.Score < 0 || request.Score > 10)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Điểm số phải nằm trong khoảng từ 0 đến 10."));

        enrollment.Status = request.NewStatus.Trim().ToUpperInvariant();
        enrollment.Score = request.Score;
        return Task.FromResult(enrollment);
    }
}