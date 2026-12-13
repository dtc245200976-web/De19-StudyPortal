using System.Net.Http.Json;
using System.Text.Json;

var baseUrl = args.Length > 0 ? args[0] : "http://localhost:5200";
using var http = new HttpClient { BaseAddress = new Uri(baseUrl) };

async Task ExecuteGraphQlAsync(string title, string query)
{
    Console.WriteLine($"\n=== {title} ===");
    var response = await http.PostAsJsonAsync("/graphql", new { query });
    var rawJson = await response.Content.ReadAsStringAsync();
    using var doc = JsonDocument.Parse(rawJson);
    Console.WriteLine(JsonSerializer.Serialize(doc, new JsonSerializerOptions { WriteIndented = true }));
}

await ExecuteGraphQlAsync("1. Danh sách sinh viên ACTIVE (Field Selection)", """
query {
  students(status: "ACTIVE") {
    id
    fullName
  }
}
""");

await ExecuteGraphQlAsync("2. Truy vấn lồng nhau Student -> Enrollments -> Course", """
query {
  studentById(id: "SV01") {
    id
    fullName
    major
    enrollments(semester: "2026-1") {
      status
      score
      course {
        code
        title
        credits
      }
    }
  }
}
""");

await ExecuteGraphQlAsync("3. Tổng hợp kết quả học tập từ cả 2 Service", """
query {
  studentAcademicSummary(studentId: "SV01") {
    fullName
    totalCourses
    passedCredits
    averageScore
  }
}
""");

await ExecuteGraphQlAsync("4. Mutation cập nhật kết quả học phần", """
mutation {
  updateEnrollmentResult(
    studentId: "SV01"
    courseId: "HP01"
    semester: "2026-1"
    newStatus: "PASSED"
    score: 9.0
  ) {
    id
    status
    score
  }
}
""");

await ExecuteGraphQlAsync("5. Kiểm thử lỗi GraphQL khi Service nội bộ trả NotFound", """
query {
  studentById(id: "SV999") {
    id
    fullName
  }
}
""");