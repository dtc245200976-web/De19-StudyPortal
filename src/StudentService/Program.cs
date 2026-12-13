using Grpc.Core;
using StudyPortal.Grpc.Student;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddGrpc();

var app = builder.Build();
app.MapGrpcService<StudentGrpcService>();
app.MapGet("/", () => "StudentService gRPC is running on port 5101.");
app.Run();

public class StudentGrpcService : StudentGrpc.StudentGrpcBase
{
    private static readonly List<StudentReply> _students =
    [
        new() { Id = "SV01", FullName = "Nguyễn Văn An", Email = "an.nv@ictu.edu.vn", Major = "CNTT", Status = "ACTIVE" },
        new() { Id = "SV02", FullName = "Trần Thị Bình", Email = "binh.tt@ictu.edu.vn", Major = "KTPM", Status = "ACTIVE" },
        new() { Id = "SV03", FullName = "Lê Hoàng Cường", Email = "cuong.lh@ictu.edu.vn", Major = "HTTT", Status = "GRADUATED" }
    ];

    public override Task<GetStudentsResponse> GetStudents(GetStudentsRequest request, ServerCallContext context)
    {
        var query = _students.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(s => s.Status.Equals(request.Status.Trim(), StringComparison.OrdinalIgnoreCase));

        var response = new GetStudentsResponse();
        response.Students.AddRange(query);
        return Task.FromResult(response);
    }

    public override Task<StudentReply> GetStudentById(GetStudentByIdRequest request, ServerCallContext context)
    {
        var student = _students.FirstOrDefault(s => s.Id.Equals(request.StudentId, StringComparison.OrdinalIgnoreCase));
        if (student is null)
            throw new RpcException(new Status(StatusCode.NotFound, $"Không tìm thấy sinh viên mã '{request.StudentId}'."));

        return Task.FromResult(student);
    }
}