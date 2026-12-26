param(
  [string]$ApiBase = "http://localhost:5213",
  [string]$ResumePath = ""
)

$ErrorActionPreference = "Stop"
$runId = Get-Date -Format "yyyyMMddHHmmss"
$password = "AIHire!Test2026"
$adminEmail = "e2e.admin.$runId@aihire.local"
$companyEmail = "e2e.company.$runId@aihire.local"
$candidateEmail = "e2e.candidate.$runId@aihire.local"
$results = [System.Collections.Generic.List[object]]::new()

function Add-Result([string]$Stage, [string]$Status, [string]$Detail) {
  $results.Add([pscustomobject]@{ Stage = $Stage; Status = $Status; Detail = $Detail })
  Write-Host "[$Status] $Stage - $Detail"
}

function Invoke-JsonApi {
  param(
    [string]$Method,
    [string]$Path,
    [object]$Body = $null,
    [string]$Token = ""
  )

  $headers = @{}
  if ($Token) { $headers.Authorization = "Bearer $Token" }
  $request = @{ Uri = "$ApiBase$Path"; Method = $Method; Headers = $headers; ContentType = "application/json" }
  if ($null -ne $Body) { $request.Body = $Body | ConvertTo-Json -Depth 10 -Compress }
  return Invoke-RestMethod @request
}

if (-not $ResumePath) {
  $resume = Get-ChildItem "$PSScriptRoot\..\Backend\Backend\wwwroot\application-resumes\*.pdf" | Select-Object -First 1
  if (-not $resume) { throw "No PDF resume is available for the upload smoke test." }
  $ResumePath = $resume.FullName
}
$ResumePath = (Resolve-Path $ResumePath).Path

try {
  Invoke-JsonApi POST "/api/auth/register" @{ name = "E2E Test Admin"; email = $adminEmail; password = $password; role = "User" } | Out-Null
  sqlcmd -S . -E -d AIBackend -b -Q "UPDATE Users SET Role='Admin', UpdatedAt=SYSUTCDATETIME() WHERE Email='$adminEmail'; IF @@ROWCOUNT <> 1 THROW 50001, 'Test admin promotion failed', 1;" | Out-Null
  $adminAuth = Invoke-JsonApi POST "/api/auth/login" @{ email = $adminEmail; password = $password }
  Add-Result "Admin bootstrap and login" "PASS" $adminEmail

  Invoke-JsonApi POST "/api/auth/register" @{ name = "AI-Hire E2E Labs"; email = $companyEmail; password = $password; role = "Company" } | Out-Null
  $companies = Invoke-JsonApi GET "/api/Company" $null $adminAuth.token
  $company = $companies | Where-Object { $_.email -eq $companyEmail } | Select-Object -First 1
  if (-not $company) { throw "Registered test company was not returned to the admin." }
  Invoke-JsonApi PUT "/api/Company/$($company.id)/approve" $null $adminAuth.token | Out-Null
  $companyAuth = Invoke-JsonApi POST "/api/auth/login" @{ email = $companyEmail; password = $password }
  Add-Result "Company registration, admin approval and login" "PASS" "CompanyId=$($company.id)"

  $job = Invoke-JsonApi POST "/api/Job" @{
    title = "E2E AI Recruitment Engineer"
    description = "Build and test ASP.NET Core and React recruitment workflows with SQL Server, REST APIs, AI analysis and responsible hiring practices."
    location = "Noida / Hybrid"
    salary = 900000
    experience = 1
    employmentType = "Full-time"
    skills = "C#, ASP.NET Core, React, SQL Server, REST API"
    preferredSkills = "AI, Gemini, Azure, Testing"
    educationRequirements = "B.Tech, BCA, MCA or equivalent"
    certificationRequirements = ""
    vacancies = 2
    lastDateToApply = (Get-Date).ToUniversalTime().AddDays(30).ToString("o")
    requiresPortfolio = $false
  } $companyAuth.token
  Add-Result "Company job publishing" "PASS" "JobId=$($job.id)"

  Invoke-JsonApi POST "/api/auth/register" @{ name = "AI-Hire E2E Candidate"; email = $candidateEmail; password = $password; role = "User" } | Out-Null
  $candidateAuth = Invoke-JsonApi POST "/api/auth/login" @{ email = $candidateEmail; password = $password }
  Add-Result "Candidate registration and login" "PASS" "UserId=$($candidateAuth.userId)"

  $uploadJson = & curl.exe -sS -X POST -H "Authorization: Bearer $($candidateAuth.token)" -F "Resume=@$ResumePath;type=application/pdf" "$ApiBase/api/Resume/upload"
  if ($LASTEXITCODE -ne 0) { throw "Resume upload curl call failed." }
  $uploadedResume = $uploadJson | ConvertFrom-Json
  if (-not $uploadedResume.id) { throw "Resume upload failed: $uploadJson" }
  Add-Result "Resume upload and parsing" "PASS" "ResumeId=$($uploadedResume.id); ATS=$($uploadedResume.atsScore)"

  $resumeAnalysis = Invoke-JsonApi GET "/api/Resume/$($uploadedResume.id)/analysis" $null $candidateAuth.token
  Add-Result "Candidate ATS analysis" "PASS" "Score=$($resumeAnalysis.atsScore)"

  $application = Invoke-JsonApi POST "/api/Application/apply" @{
    jobId = $job.id
    resumeId = $uploadedResume.id
    name = "AI-Hire E2E Candidate"
    email = $candidateEmail
    contact = "9876543210"
    qualification = "Bachelor of Technology"
    course = "Computer Science"
    collegeName = "AI-Hire Test Institute"
    skills = @("C#", "ASP.NET Core", "React", "SQL Server", "REST API", "AI")
    experience = 1
  } $candidateAuth.token
  if (-not $application.success) { throw "Application API returned failure: $($application.message)" }
  Add-Result "Candidate application and job ATS matching" "PASS" "ApplicationId=$($application.applicationId); ATS=$($application.atsScore)"

  $applicants = Invoke-JsonApi GET "/api/Application/job/$($job.id)" $null $companyAuth.token
  $companyApplication = $applicants | Where-Object { $_.id -eq $application.applicationId } | Select-Object -First 1
  if (-not $companyApplication) { throw "Company could not retrieve the candidate application." }
  Add-Result "Recruiter applicant review" "PASS" "Candidate=$($companyApplication.name)"

  try {
    $aiAnalysis = Invoke-JsonApi POST "/api/Application/$($application.applicationId)/ai-analysis" $null $companyAuth.token
    $aiSummary = if ($aiAnalysis.summary) { [string]$aiAnalysis.summary } else { $aiAnalysis | ConvertTo-Json -Compress -Depth 4 }
    Add-Result "Gemini recruiter AI analysis" "PASS" ($aiSummary.Substring(0, [Math]::Min(140, $aiSummary.Length)))
  } catch {
    Add-Result "Gemini recruiter AI analysis" "FAIL" $_.Exception.Message
  }

  Invoke-JsonApi PUT "/api/Application/$($application.applicationId)/status" @{ status = "Shortlisted" } $companyAuth.token | Out-Null
  Add-Result "Application shortlist" "PASS" "Shortlisted"

  $interview = Invoke-JsonApi POST "/api/Interview" @{
    applicationId = $application.applicationId
    round = "Technical Round"
    interviewType = "Video"
    scheduledAt = (Get-Date).ToUniversalTime().AddDays(2).ToString("o")
    durationMinutes = 45
    meetingLink = "https://meet.example.com/ai-hire-e2e"
    location = "Online"
    instructions = "E2E functional interview test."
  } $companyAuth.token
  Add-Result "Interview scheduling" "PASS" "InterviewId=$($interview.id)"

  Invoke-JsonApi PUT "/api/Application/$($application.applicationId)/status" @{ status = "Interview" } $companyAuth.token | Out-Null
  Invoke-JsonApi PUT "/api/Interview/$($interview.id)/status" @{ status = "Completed" } $companyAuth.token | Out-Null
  Invoke-JsonApi PUT "/api/Application/$($application.applicationId)/status" @{ status = "Hired" } $companyAuth.token | Out-Null
  Add-Result "Interview completion and final hiring" "PASS" "Application status=Hired"

  $candidateApplications = Invoke-JsonApi GET "/api/Application/my-applications" $null $candidateAuth.token
  $finalApplication = $candidateApplications | Where-Object { $_.id -eq $application.applicationId } | Select-Object -First 1
  $candidateInterviews = Invoke-JsonApi GET "/api/Interview/user" $null $candidateAuth.token
  $notifications = Invoke-JsonApi GET "/api/Notification" $null $candidateAuth.token
  if ($finalApplication.status -ne "Hired") { throw "Candidate final status was '$($finalApplication.status)', expected Hired." }
  if (-not ($candidateInterviews | Where-Object { $_.id -eq $interview.id })) { throw "Scheduled interview is missing from candidate portal." }
  Add-Result "Candidate final status, interview and notifications" "PASS" "Status=$($finalApplication.status); Notifications=$(@($notifications).Count)"
}
catch {
  Add-Result "Workflow stopped" "FAIL" $_.Exception.Message
}
finally {
  Write-Host "`n=== AI-Hire E2E Recruitment Report ==="
  $results | Format-Table -AutoSize
  Write-Host "RunId: $runId"
  Write-Host "Test company: $companyEmail"
  Write-Host "Test candidate: $candidateEmail"
  if ($results.Status -contains "FAIL") { exit 1 }
}
