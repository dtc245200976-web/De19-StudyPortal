using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.SignalR;
using StudyPortal.Grpc.Course;
using StudyPortal.Grpc.Student;

var builder = WebApplication.CreateBuilder(args);

// 1. Đăng ký gRPC Clients tới 2 service độc lập
builder.Services.AddSingleton(_ => new StudentGrpc.StudentGrpcClient(GrpcChannel.ForAddress("http://localhost:5101")));
builder.Services.AddSingleton(_ => new CourseGrpc.CourseGrpcClient(GrpcChannel.ForAddress("http://localhost:5102")));

// 2. Đăng ký SignalR cho thông báo thời gian thực
builder.Services.AddSignalR();

// 3. Cấu hình GraphQL Server (HotChocolate)
builder.Services
    .AddGraphQLServer()
    .AddQueryType<StudyQuery>()
    .AddMutationType<StudyMutation>()
    .AddErrorFilter<GrpcToGraphQlErrorFilter>();

var app = builder.Build();

// Phục vụ trang web kiểm thử trong wwwroot/index.html
app.UseDefaultFiles();
app.UseStaticFiles();

// Endpoint kiểm tra trạng thái máy chủ
app.MapGet("/api/status", () => Results.Ok(new
{
    service = "StudyGraphqlApi",
    status = "running",
    graphqlEndpoint = "/graphql",
    signalrHub = "/hubs/study"
}));

app.MapGraphQL("/graphql");
app.MapHub<StudyHub>("/hubs/study");

app.Run();

// ==================== SIGNALR HUB ====================
public sealed class StudyHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        await Clients.All.SendAsync("SystemMessage", $"Client {Context.ConnectionId[..8]} đã kết nối.");
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await Clients.All.SendAsync("SystemMessage", $"Client {Context.ConnectionId[..8]} đã ngắt kết nối.");
        await base.OnDisconnectedAsync(exception);
    }
}

// ==================== GRAPHQL TYPES ====================
public record Course(string Id, string Code, string Title, int Credits, string Semester);

public class Enrollment
{
    public string Id { get; init; } = "";
    public string StudentId { get; init; } = "";
    public string CourseId { get; init; } = "";
    public string Semester { get; init; } = "";
    public string Status { get; init; } = "";
    public double Score { get; init; }

    public async Task<Course?> GetCourseAsync([Service] CourseGrpc.CourseGrpcClient courseClient)
    {
        var res = await courseClient.GetCoursesAsync(new GetCoursesRequest());
        var c = res.Courses.FirstOrDefault(x => x.Id == CourseId);
        return c is null ? null : new Course(c.Id, c.Code, c.Title, c.Credits, c.Semester);
    }
}

public class Student
{
    public string Id { get; init; } = "";
    public string FullName { get; init; } = "";
    public string Email { get; init; } = "";
    public string Major { get; init; } = "";
    public string Status { get; init; } = "";

    public async Task<List<Enrollment>> GetEnrollmentsAsync(
        string? semester,
        string? status,
        [Service] CourseGrpc.CourseGrpcClient courseClient)
    {
        var res = await courseClient.GetEnrollmentsAsync(new GetEnrollmentsRequest
        {
            StudentId = Id,
            Semester = semester ?? "",
            Status = status ?? ""
        });

        return res.Enrollments.Select(e => new Enrollment
        {
            Id = e.Id,
            StudentId = e.StudentId,
            CourseId = e.CourseId,
            Semester = e.Semester,
            Status = e.Status,
            Score = e.Score
        }).ToList();
    }
}

public record StudentAcademicSummary(
    string StudentId,
    string FullName,
    string Major,
    int TotalCourses,
    int PassedCredits,
    double AverageScore);

// ==================== QUERY & MUTATION ====================
public class StudyQuery
{
    public async Task<List<Student>> GetStudentsAsync(
        string? status,
        [Service] StudentGrpc.StudentGrpcClient studentClient)
    {
        var res = await studentClient.GetStudentsAsync(new GetStudentsRequest { Status = status ?? "" });
        return res.Students.Select(s => new Student
        {
            Id = s.Id, FullName = s.FullName, Email = s.Email, Major = s.Major, Status = s.Status
        }).ToList();
    }

    public async Task<Student> GetStudentByIdAsync(
        string id,
        [Service] StudentGrpc.StudentGrpcClient studentClient)
    {
        var s = await studentClient.GetStudentByIdAsync(new GetStudentByIdRequest { StudentId = id });
        return new Student
        {
            Id = s.Id, FullName = s.FullName, Email = s.Email, Major = s.Major, Status = s.Status
        };
    }

    public async Task<List<Course>> GetCoursesAsync(
        string? semester,
        [Service] CourseGrpc.CourseGrpcClient courseClient)
    {
        var res = await courseClient.GetCoursesAsync(new GetCoursesRequest { Semester = semester ?? "" });
        return res.Courses.Select(c => new Course(c.Id, c.Code, c.Title, c.Credits, c.Semester)).ToList();
    }

    public async Task<List<Enrollment>> GetEnrollmentsAsync(
        string? semester,
        string? courseId,
        string? status,
        [Service] CourseGrpc.CourseGrpcClient courseClient)
    {
        var res = await courseClient.GetEnrollmentsAsync(new GetEnrollmentsRequest
        {
            Semester = semester ?? "",
            CourseId = courseId ?? "",
            Status = status ?? ""
        });
        return res.Enrollments.Select(e => new Enrollment
        {
            Id = e.Id, StudentId = e.StudentId, CourseId = e.CourseId,
            Semester = e.Semester, Status = e.Status, Score = e.Score
        }).ToList();
    }

    public async Task<StudentAcademicSummary> GetStudentAcademicSummaryAsync(
        string studentId,
        [Service] StudentGrpc.StudentGrpcClient studentClient,
        [Service] CourseGrpc.CourseGrpcClient courseClient)
    {
        var studentTask = studentClient.GetStudentByIdAsync(new GetStudentByIdRequest { StudentId = studentId }).ResponseAsync;
        var enrollmentsTask = courseClient.GetEnrollmentsAsync(new GetEnrollmentsRequest { StudentId = studentId }).ResponseAsync;
        var coursesTask = courseClient.GetCoursesAsync(new GetCoursesRequest()).ResponseAsync;

        await Task.WhenAll(studentTask, enrollmentsTask, coursesTask);

        var student = studentTask.Result;
        var enrollments = enrollmentsTask.Result.Enrollments;
        var courseMap = coursesTask.Result.Courses.ToDictionary(c => c.Id, c => c.Credits);

        var passedEnrollments = enrollments.Where(e => e.Status == "PASSED").ToList();
        int passedCredits = passedEnrollments.Sum(e => courseMap.GetValueOrDefault(e.CourseId, 0));
        double avgScore = passedEnrollments.Count > 0 ? Math.Round(passedEnrollments.Average(e => e.Score), 2) : 0.0;

        return new StudentAcademicSummary(
            student.Id, student.FullName, student.Major,
            enrollments.Count, passedCredits, avgScore);
    }
}

public class StudyMutation
{
    public async Task<Enrollment> UpdateEnrollmentResultAsync(
        string studentId,
        string courseId,
        string semester,
        string newStatus,
        double score,
        [Service] StudentGrpc.StudentGrpcClient studentClient,
        [Service] CourseGrpc.CourseGrpcClient courseClient,
        [Service] IHubContext<StudyHub> hubContext)
    {
        await studentClient.GetStudentByIdAsync(new GetStudentByIdRequest { StudentId = studentId });

        var updated = await courseClient.UpdateEnrollmentStatusAsync(new UpdateEnrollmentRequest
        {
            StudentId = studentId,
            CourseId = courseId,
            Semester = semester,
            NewStatus = newStatus,
            Score = score
        });

        // Phát thông báo thời gian thực tới tất cả các tab trình duyệt qua SignalR
        await hubContext.Clients.All.SendAsync(
            "EnrollmentUpdated",
            $"Cập nhật kết quả: SV {updated.StudentId} - HP {updated.CourseId} ({updated.Semester}) -> {updated.Status} ({updated.Score} điểm)");

        return new Enrollment
        {
            Id = updated.Id,
            StudentId = updated.StudentId,
            CourseId = updated.CourseId,
            Semester = updated.Semester,
            Status = updated.Status,
            Score = updated.Score
        };
    }
}

// ==================== ÁNH XẠ LỖI gRPC SANG GRAPHQL ====================
public class GrpcToGraphQlErrorFilter : IErrorFilter
{
    public IError OnError(IError error)
    {
        if (error.Exception is RpcException rpcEx)
        {
            var errorCode = rpcEx.StatusCode switch
            {
                StatusCode.NotFound => "RESOURCE_NOT_FOUND",
                StatusCode.InvalidArgument => "BAD_USER_INPUT",
                StatusCode.Unavailable => "UPSTREAM_SERVICE_UNAVAILABLE",
                _ => "INTERNAL_RPC_ERROR"
            };

            return ErrorBuilder.New()
                .SetMessage(rpcEx.Status.Detail)
                .SetCode(errorCode)
                .SetExtension("grpcStatus", rpcEx.StatusCode.ToString())
                .Build();
        }
        return error;
    }
}