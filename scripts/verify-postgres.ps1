param([int]$DatabasePort = 55439, [int]$ApiPort = 5053)
# Geçici PostgreSQL ile, API yeniden başlatıldığında kayıtların kalıp kalmadığını kontrol eder.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$container = 'studio-pg-test-' + [Guid]::NewGuid().ToString('N').Substring(0, 10)
$apiProcess = $null
$baseUrl = "http://localhost:$ApiPort"

function DockerCheck([string[]]$DockerArgs) {
    & docker @DockerArgs
    if ($LASTEXITCODE -ne 0) { throw "Docker command failed: $($DockerArgs[0])" }
}
function Start-TestApi {
    $info = New-Object System.Diagnostics.ProcessStartInfo
    $info.FileName = 'dotnet'
    $info.Arguments = '"' + (Join-Path $root 'bin/Debug/net10.0/StudioManagement.dll') + '"'
    $info.WorkingDirectory = $root
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    $info.EnvironmentVariables['ASPNETCORE_ENVIRONMENT'] = 'Development'
    $info.EnvironmentVariables['DOTNET_ENVIRONMENT'] = 'Development'
    $info.EnvironmentVariables['Demo__Public'] = 'false'
    $info.EnvironmentVariables.Remove('RENDER')
    $info.EnvironmentVariables.Remove('DOTNET_RUNNING_IN_CONTAINER')
    $info.EnvironmentVariables['PORT'] = "$ApiPort"
    $info.EnvironmentVariables['Storage__Provider'] = 'Postgres'
    # Yalnızca geçici, loopback'e bağlı test container'ı; gerçek parola/bağlantı yok.
    $info.EnvironmentVariables['ConnectionStrings__StudioDatabase'] = "Host=127.0.0.1;Port=$DatabasePort;Database=studio_test;Username=studio_backend;SSL Mode=Disable;Timeout=5"
    $script:apiProcess = [Diagnostics.Process]::Start($info)
    $script:stdout = $script:apiProcess.StandardOutput.ReadToEndAsync()
    $script:stderr = $script:apiProcess.StandardError.ReadToEndAsync()
    for ($i = 0; $i -lt 40; $i++) {
        if ($script:apiProcess.HasExited) { throw "Test API exited: $($script:stderr.GetAwaiter().GetResult())" }
        try { $null = Invoke-RestMethod "$baseUrl/api/dashboard/getDashboardSummary"; return } catch { Start-Sleep -Milliseconds 250 }
    }
    throw 'Postgres test API did not become ready'
}
function Stop-TestApi {
    if ($script:apiProcess -and -not $script:apiProcess.HasExited) {
        $script:apiProcess.Kill(); $script:apiProcess.WaitForExit()
    }
}
try {
    DockerCheck @('run','--rm','-d','--name',$container,'-p',"127.0.0.1:${DatabasePort}:5432",'-e','POSTGRES_HOST_AUTH_METHOD=trust','-e','POSTGRES_DB=studio_test','postgres:17-alpine')
    $ready = $false
    for ($i = 0; $i -lt 60; $i++) {
        & docker exec $container pg_isready -h 127.0.0.1 -U postgres -d studio_test *> $null
        if ($LASTEXITCODE -eq 0) { $ready = $true; break }
        Start-Sleep -Milliseconds 500
    }
    if (-not $ready) { throw 'Test PostgreSQL did not become ready' }
    DockerCheck @('exec',$container,'psql','-U','postgres','-d','studio_test','-v','ON_ERROR_STOP=1','-c','CREATE ROLE anon; CREATE ROLE authenticated; CREATE ROLE service_role BYPASSRLS;')
    foreach ($file in @('01_schema.sql','02_seed.sql','03_features.sql','04_ek_ozellikler.sql')) {
        DockerCheck @('cp',(Join-Path $root "database/$file"),"${container}:/tmp/$file")
        # 03 calismadan API acilmamali; eksik dosya baslangicta anlasilir bicimde soylenmeli.
        if ($file -eq '03_features.sql') {
            $startError = ''
            try { Start-TestApi } catch { $startError = "$_" }
            Stop-TestApi
            if ($startError -notmatch '03_features\.sql') { throw "Missing 03_features.sql was not reported at startup: $startError" }
            Write-Output 'PASS: Missing 03_features.sql is reported at startup.'
        }
        DockerCheck @('exec',$container,'psql','-U','postgres','-d','studio_test','-v','ON_ERROR_STOP=1','-f',"/tmp/$file")
    }
    Start-TestApi
    & (Join-Path $PSScriptRoot 'verify-api.ps1') -BaseUrl $baseUrl
    # Yeni ozelliklerin kaydi: yeniden baslatmadan sonra da durmali.
    function Post($path, $body) { Invoke-RestMethod "$baseUrl$path" -Method Post -ContentType 'application/json' -Body (ConvertTo-Json $body) }
    $room = Post '/api/rooms/createRoom' @{ name = 'Kalici Salon'; capacity = 7 }
    $trainer = Post '/api/trainers/createTrainer' @{ name = 'Kalici Egitmen'; hourlyFee = 700 }
    $lessonType = Post '/api/lesson-types/createLessonType' @{ name = 'Kalici Ders' }
    $null = Post '/api/sessions/addSessionMember/5' @{ memberId = 13 }
    $paidDue = Post '/api/members/createMemberDue/13' @{ period = '2003-01'; amount = 1000; isPaid = $true }
    $reportBefore = ConvertTo-Json (Invoke-RestMethod "$baseUrl/api/reports/getCollectionReport") -Depth 10
    Stop-TestApi
    Start-TestApi
    $member = Invoke-RestMethod "$baseUrl/api/members/getMemberById/13"
    $fee = Invoke-RestMethod "$baseUrl/api/members/getMemberMonthlyFee/13"
    $session = Invoke-RestMethod "$baseUrl/api/sessions/getSessionById/5"
    if ($member.name -ne 'Guncel Uye' -or $fee.monthlyFee -ne 2500 -or $session.time -ne '11.45') { throw 'Restart persistence failed' }
    Write-Output 'PASS: Member, monthly fee and session persisted across API restart.'
    $savedRoom = Invoke-RestMethod "$baseUrl/api/rooms/getRoomById/$($room.id)"
    $savedTrainer = Invoke-RestMethod "$baseUrl/api/trainers/getTrainerById/$($trainer.id)"
    $savedLessonType = Invoke-RestMethod "$baseUrl/api/lesson-types/getLessonTypeById/$($lessonType.id)"
    $savedMembers = Invoke-RestMethod "$baseUrl/api/sessions/getSessionMembers/5"
    $savedDue = Invoke-RestMethod "$baseUrl/api/members/getMemberDue/13/2003-01"
    if ($savedRoom.capacity -ne 7 -or $savedTrainer.name -ne 'Kalici Egitmen' -or $savedLessonType.name -ne 'Kalici Ders') { throw 'Room, trainer or lesson type was not persisted' }
    if (@($savedMembers.members)[0].memberId -ne 13 -or $savedDue.paidOn -ne $paidDue.paidOn -or -not $savedDue.paidOn) { throw 'Registration or payment date was not persisted' }
    if ((ConvertTo-Json (Invoke-RestMethod "$baseUrl/api/reports/getCollectionReport") -Depth 10) -ne $reportBefore) { throw 'Report changed after restart' }
    Write-Output 'PASS: Room, trainer, lesson type, registration, payment date and report persisted across API restart.'
    DockerCheck @('exec',$container,'psql','-U','postgres','-d','studio_test','-v','ON_ERROR_STOP=1','-f','/tmp/02_seed.sql')
    if ((Invoke-RestMethod "$baseUrl/api/members/getMemberById/13").name -ne 'Guncel Uye' -or (Invoke-RestMethod "$baseUrl/api/dashboard/getDashboardSummary").members -ne 13) { throw 'Seed rerun overwrote data' }
    if ((ConvertTo-Json (Invoke-RestMethod "$baseUrl/api/reports/getCollectionReport") -Depth 10) -ne $reportBefore) { throw 'Seed rerun changed dues' }
    Write-Output 'PASS: Seed rerun preserved existing data.'
    $securitySql = @'
DO $$
DECLARE role_name text;
BEGIN
  FOREACH role_name IN ARRAY ARRAY['anon','authenticated','service_role'] LOOP
    IF has_schema_privilege(role_name, 'studio', 'USAGE') OR has_table_privilege(role_name, 'studio.members', 'SELECT')
       OR has_table_privilege(role_name, 'studio.session_registrations', 'SELECT') THEN
      RAISE EXCEPTION 'Data API role has private access';
    END IF;
  END LOOP;
  IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'studio_backend' AND (rolsuper OR rolbypassrls OR rolcreatedb OR rolcreaterole)) THEN
    RAISE EXCEPTION 'Backend has excessive privileges';
  END IF;
  IF (SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname='studio' AND c.relkind='r' AND c.relrowsecurity AND c.relforcerowsecurity) <> 8 THEN
    RAISE EXCEPTION 'RLS missing';
  END IF;
  IF NOT has_table_privilege('studio_backend', 'studio.members', 'DELETE') THEN
    RAISE EXCEPTION 'Backend cannot delete members';
  END IF;
  IF has_schema_privilege('studio_backend', 'studio', 'CREATE')
     OR EXISTS (SELECT 1 FROM pg_class c WHERE c.relnamespace = 'studio'::regnamespace AND c.relkind = 'r' AND has_table_privilege('studio_backend', c.oid, 'TRUNCATE'))
     OR has_table_privilege('studio_backend', 'studio.session_registrations', 'UPDATE')
     OR has_column_privilege('studio_backend', 'studio.rooms', 'id', 'UPDATE') THEN
    RAISE EXCEPTION 'Backend has excessive write privileges';
  END IF;
END $$;
'@
    DockerCheck @('exec',$container,'psql','-U','postgres','-d','studio_test','-v','ON_ERROR_STOP=1','-c',$securitySql)
    Write-Output 'PASS: RLS and least-privilege roles verified in isolated PostgreSQL.'
    # Servis atlansa bile FK ve CHECK kurallari veriyi korur; backend rolunun kendisiyle denenir.
    $guardSql = @'
SET ROLE studio_backend;
DO $$
BEGIN
  BEGIN
    DELETE FROM studio.rooms WHERE id = 1;
    RAISE EXCEPTION 'Room with sessions was deleted';
  EXCEPTION WHEN foreign_key_violation THEN NULL; END;
  BEGIN
    DELETE FROM studio.enrollments WHERE member_id = 1;
    DELETE FROM studio.session_registrations WHERE member_id = 1;
    DELETE FROM studio.membership_dues WHERE member_id = 1 AND NOT is_paid;
    DELETE FROM studio.members WHERE id = 1;
    RAISE EXCEPTION 'Member with paid dues was deleted';
  EXCEPTION WHEN foreign_key_violation THEN NULL; END;
  BEGIN
    UPDATE studio.membership_dues SET paid_on = NULL WHERE member_id = 1 AND is_paid;
    RAISE EXCEPTION 'Paid due without a payment date was accepted';
  EXCEPTION WHEN check_violation THEN NULL; END;
  BEGIN
    INSERT INTO studio.rooms (name) VALUES (' RING SALONU ');
    RAISE EXCEPTION 'Duplicate room name was accepted';
  EXCEPTION WHEN unique_violation THEN NULL; END;
  BEGIN
    INSERT INTO studio.sessions (session_date, start_time, lesson_type_id, room_id, trainer_id)
        SELECT session_date, start_time, lesson_type_id, room_id, 4 FROM studio.sessions WHERE id = 1;
    RAISE EXCEPTION 'Double booked room was accepted';
  EXCEPTION WHEN unique_violation THEN NULL; END;
END $$;
'@
    DockerCheck @('exec',$container,'psql','-U','postgres','-d','studio_test','-v','ON_ERROR_STOP=1','-c',$guardSql)
    Write-Output 'PASS: Foreign key, check and unique rules protect the data without the service.'
    # Son adim: aidatlar ve bir salon silinmisken de seed hatasiz calismali.
    DockerCheck @('exec',$container,'psql','-U','postgres','-d','studio_test','-v','ON_ERROR_STOP=1','-c',"DELETE FROM studio.membership_dues; DELETE FROM studio.sessions WHERE room_id = 3; UPDATE studio.rooms SET name = 'Eski' WHERE id = 3; DELETE FROM studio.rooms WHERE id = 3; INSERT INTO studio.rooms (name) VALUES ('Kafes Salonu');")
    DockerCheck @('exec',$container,'psql','-U','postgres','-d','studio_test','-v','ON_ERROR_STOP=1','-f','/tmp/02_seed.sql')
    Write-Output 'PASS: Seed rerun works after dues and a seed room were deleted.'
    Write-Output 'SUCCESS: PostgreSQL HTTP, persistence, seed and access checks passed.'
} finally {
    Stop-TestApi
    & docker rm -f $container *> $null
}
