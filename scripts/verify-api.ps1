param([string]$BaseUrl = 'http://localhost:5050')
# API yanıtlarını, eski yolların kapalı olduğunu ve tarayıcı erişimini kontrol eder.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Net.Http
$client = New-Object System.Net.Http.HttpClient
$client.BaseAddress = [Uri]$BaseUrl
$script:checks = 0

function Assert($condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
    $script:checks++
    Write-Output "PASS: $message"
}

function Send([string]$method, [string]$path, $body = $null, [int]$expected = 200, [string]$origin = '', [string]$corsMethod = 'PUT') {
    $request = New-Object System.Net.Http.HttpRequestMessage([System.Net.Http.HttpMethod]::new($method), $path)
    if ($null -ne $body) {
        $json = ConvertTo-Json -InputObject $body -Depth 10 -Compress
        $request.Content = New-Object System.Net.Http.StringContent($json, [Text.Encoding]::UTF8, 'application/json')
    }
    if ($origin) { $request.Headers.Add('Origin', $origin) }
    if ($method -eq 'OPTIONS') {
        $request.Headers.Add('Access-Control-Request-Method', $corsMethod)
        $request.Headers.Add('Access-Control-Request-Headers', 'content-type')
    }
    $response = $client.SendAsync($request).GetAwaiter().GetResult()
    $raw = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
    if ([int]$response.StatusCode -ne $expected) { throw "$method $path expected $expected, got $([int]$response.StatusCode): $raw" }
    $script:checks++
    Write-Host "PASS: $method $path -> $expected"
    $data = if ($raw -and $response.Content.Headers.ContentType.MediaType -match 'json') { ConvertFrom-Json $raw } else { $raw }
    $result = [pscustomobject]@{ Data = $data; Raw = $raw; Headers = $response.Headers.ToString() }
    $response.Dispose()
    $request.Dispose()
    return $result
}

# Liste yanitini her zaman dizi yapar; tek veya sifir kayitta Count guvenli calisir.
function Rows($response) { return ,@($response.Data | Where-Object { $null -ne $_ }) }

# Ayni anda giden istekler: servis kontrolunden sonraki yarislari dener.
function SendTogether([object[]]$items) {
    $tasks = @(foreach ($item in $items) {
        $request = New-Object System.Net.Http.HttpRequestMessage([System.Net.Http.HttpMethod]::new($item.method), $item.path)
        if ($item.body) {
            $json = ConvertTo-Json -InputObject $item.body -Depth 10 -Compress
            $request.Content = New-Object System.Net.Http.StringContent($json, [Text.Encoding]::UTF8, 'application/json')
        }
        $client.SendAsync($request)
    })
    return ,@(foreach ($task in $tasks) { [int]$task.GetAwaiter().GetResult().StatusCode })
}

try {
    $zone = try { [TimeZoneInfo]::FindSystemTimeZoneById('Europe/Istanbul') } catch { [TimeZoneInfo]::FindSystemTimeZoneById('Turkey Standard Time') }
    $today = [TimeZoneInfo]::ConvertTimeFromUtc([DateTime]::UtcNow, $zone).ToString('yyyy-MM-dd')
    $period = $today.Substring(0, 7)
    $summary = (Send GET '/api/dashboard/getDashboardSummary').Data
    Assert ($summary.rooms -eq 3 -and $summary.members -eq 12 -and $summary.trainers -eq 4) 'Initial summary is 3 / 12 / 4 (run against a fresh server)'
    $todayRows = (Send GET '/api/sessions/getTodaySessions').Data
    Assert ($todayRows.Count -eq 2) 'Today excludes yesterday and tomorrow'
    Assert ($todayRows[0].id -eq 1 -and $todayRows[0].time -eq '17.00' -and $todayRows[0].lesson -eq 'Boks' -and $todayRows[0].room -eq 'Ring Salonu' -and $todayRows[0].trainer -eq 'Ece') 'React table contract'
    Assert ((@($todayRows[0].PSObject.Properties.Name | Sort-Object) -join ',') -eq 'id,lesson,room,time,trainer') 'Today DTO has exactly the five contracted fields'
    Assert ((Send GET '/api/rooms/getRooms').Data.Count -eq $summary.rooms) 'Rooms and summary share data'
    Assert ((Send GET '/api/trainers/getTrainers').Data.Count -eq $summary.trainers) 'Trainers and summary share data'
    Assert ((Send GET '/api/lesson-types/getLessonTypes').Data.Count -eq 3) 'Lesson options available'
    Assert ((Send GET '/api/members/getMembers').Data.Count -eq $summary.members) 'Members and summary share data'

    # Yeni ozelliklerin ornek verisi (yazma testlerinden once okunur).
    $seedRooms = Rows (Send GET '/api/rooms/getRooms')
    Assert (($seedRooms.capacity -join ',') -eq '3,8,12') 'Seed room capacities are 3, 8 and 12'
    $seedMembers = (Send GET '/api/sessions/getSessionMembers/1').Data
    Assert ($seedMembers.capacity -eq 3 -and ($seedMembers.members.memberId -join ',') -eq '1,2,3,4' -and ($seedMembers.members.isWaiting -join ',') -eq 'False,False,False,True') 'Seed session 1 has three places and member 4 waits'
    Assert ((@((Send GET '/api/sessions/getSessionMembers/2').Data.members.memberId) -join ',') -eq '5,6') 'Seed session 2 has members 5 and 6'
    $seedSession = (Send GET '/api/sessions/getSessionById/1').Data
    Assert ($seedSession.capacity -eq 3 -and $seedSession.memberCount -eq 4) 'Session DTO has capacity and member count including waiting'
    $seedDues = Rows (Send GET '/api/members/getDues')
    Assert ($seedDues.Count -eq 6 -and $seedDues[0].period -eq $period -and $seedDues[5].period -lt $period) 'Seed dues are listed with the newest period first'
    Assert (($seedDues[0..3].memberId -join ',') -eq '3,4,2,1') 'Dues of one period are ordered by member name'
    Assert (@($seedDues | Where-Object { $_.isPaid -ne ($null -ne $_.paidOn) }).Count -eq 0) 'Only paid dues have a payment date'
    Assert ((Send GET '/api/members/getMemberById/1').Data.monthlyFee -eq 1800) 'Member DTO has the monthly fee'

    # Egitmen kazanci: yalnizca o ayin biten dersleri, sure x saatlik ucret.
    $earnA = (Send POST '/api/sessions/createSession' @{ date = '2001-03-05'; time = '10.00'; lessonTypeId = 1; roomId = 1; trainerId = 2; durationMinutes = 90 } 201).Data
    $earnB = (Send POST '/api/sessions/createSession' @{ date = '2001-03-31'; time = '10.00'; lessonTypeId = 1; roomId = 1; trainerId = 2 } 201).Data
    $earnC = (Send POST '/api/sessions/createSession' @{ date = '2001-04-01'; time = '10.00'; lessonTypeId = 1; roomId = 1; trainerId = 2 } 201).Data
    Assert ($earnA.durationMinutes -eq 90 -and $earnB.durationMinutes -eq 60) 'Session duration is stored and defaults to one hour'
    $earnings = (Send GET '/api/reports/getTrainerEarnings?period=2001-03').Data
    $row = $earnings.trainers | Where-Object trainerId -eq 2
    Assert ($row.sessions -eq 2 -and $row.minutes -eq 150 -and $row.amount -eq 1375 -and $earnings.total -eq 1375 -and @($earnings.trainers).Count -eq 4) 'Trainer earnings use duration and hourly fee of one month'
    $future = (Send POST '/api/sessions/createSession' @{ date = '2099-03-05'; time = '10.00'; lessonTypeId = 1; roomId = 1; trainerId = 2 } 201).Data
    Assert ((Send GET '/api/reports/getTrainerEarnings?period=2099-03').Data.total -eq 0) 'Future sessions earn nothing yet'
    $null = Send GET '/api/reports/getTrainerEarnings?period=2001-13' $null 400
    $null = Send GET '/api/reports/getTrainerEarnings'
    $null = Send PUT "/api/sessions/updateSession/$($earnA.id)" @{ date = '2001-03-05'; time = '10.00'; lessonTypeId = 1; roomId = 1; trainerId = 2; durationMinutes = 5 } 400
    $copy = (Send POST '/api/sessions/copyWeek' @{ sourceDate = '2001-03-05'; targetDate = '2001-05-07' }).Data
    $copied = Rows (Send GET '/api/sessions/getSessions?date=2001-05-07')
    Assert ($copy.copied -eq 1 -and $copied[0].durationMinutes -eq 90) 'Copied session keeps its duration'
    foreach ($id in $earnA.id, $earnB.id, $earnC.id, $future.id, $copied[0].id) { $null = Send DELETE "/api/sessions/deleteSession/$id" $null 204 }

    # Ileri tarihe alinan dersin yoklamasi silinir; uyesiz ders de tasinabilir.
    $move = @{ date = '2001-03-05'; time = '10.00'; lessonTypeId = 1; roomId = 1; trainerId = 2 }
    $moveId = (Send POST '/api/sessions/createSession' $move 201).Data.id
    $null = Send PUT "/api/sessions/updateSession/$moveId" ($move + @{ durationMinutes = 45 })
    $null = Send POST "/api/sessions/addSessionMember/$moveId" @{ memberId = 1 } 201
    $null = Send PUT "/api/sessions/updateAttendance/$moveId/1" @{ attended = $true }
    $move.date = '2099-03-05'
    $null = Send PUT "/api/sessions/updateSession/$moveId" $move
    Assert ($null -eq (Send GET "/api/sessions/getSessionMembers/$moveId").Data.members[0].attended) 'Moving a session to the future clears attendance'
    $null = Send DELETE "/api/sessions/removeSessionMember/$moveId/1" $null 204
    $null = Send PUT "/api/sessions/updateSession/$moveId" $move
    $null = Send DELETE "/api/sessions/deleteSession/$moveId" $null 204

    # Yoklama: isaretleme, geri alma ve kurallar. Sonda her sey eski haline doner.
    $marked = (Send PUT '/api/sessions/updateAttendance/1/1' @{ attended = $true }).Data
    Assert ($marked.members[0].attended -eq $true -and $null -eq $marked.members[1].attended) 'Attendance is stored for one member only'
    $null = Send PUT '/api/sessions/updateAttendance/1/2' @{ attended = $false }
    $present = (Send GET '/api/members/getMemberSummary/1').Data
    $absent = (Send GET '/api/members/getMemberSummary/2').Data
    Assert ($present.attendedCount -eq 1 -and $present.attendanceTotal -eq 1 -and $absent.attendedCount -eq 0 -and $absent.attendanceTotal -eq 1) 'Member summary counts attendance'
    $null = Send PUT '/api/sessions/updateAttendance/1/4' @{ attended = $true } 409
    $null = Send PUT '/api/sessions/updateAttendance/1/9' @{ attended = $true } 404
    $null = Send PUT '/api/sessions/updateAttendance/999999/1' @{ attended = $true } 404
    $null = Send POST '/api/sessions/addSessionMember/3' @{ memberId = 1 } 201
    $null = Send PUT '/api/sessions/updateAttendance/3/1' @{ attended = $true } 400
    $null = Send DELETE '/api/sessions/removeSessionMember/3/1' $null 204
    foreach ($id in 1, 2) { $null = Send PUT "/api/sessions/updateAttendance/1/$id" @{ attended = $null } }
    Assert ((Send GET '/api/members/getMemberSummary/1').Data.attendanceTotal -eq 0) 'Attendance mark can be removed'

    $sessionBody = @{ date = $today; time = '09.30'; lessonTypeId = 3; roomId = 3; trainerId = 4 }
    $createdResponse = Send POST '/api/sessions/createSession' $sessionBody 201
    $sessionId = $createdResponse.Data.id
    Assert ($createdResponse.Headers -match "/api/sessions/getSessionById/$sessionId") 'Session Created response has Location'
    Assert ((Send GET "/api/sessions/getSessionById/$sessionId").Data.lesson -eq 'MMA') 'Created session is readable with lesson name'
    $sessionBody.time = '11.45'; $sessionBody.roomId = 2; $sessionBody.trainerId = 1
    $null = Send PUT "/api/sessions/updateSession/$sessionId" $sessionBody
    $sessions = (Send GET "/api/sessions/getSessions?date=$today&roomId=2").Data
    $updated = $sessions | Where-Object id -eq $sessionId
    Assert ($updated.time -eq '11.45' -and $updated.room -eq 'Tatami Salonu' -and $updated.trainer -eq 'Ece') 'Updated session is returned by combined filters with names'
    Assert (@((Send GET '/api/sessions/getTodaySessions').Data | Where-Object id -eq $sessionId).Count -eq 1) 'Created session appears in today table'
    Assert ((Send GET '/api/sessions/getSessions?date=2000-01-01').Data.Count -eq 0) 'Empty date filter'

    $memberResponse = Send POST '/api/members/createMember' @{ name = 'Test Uyesi' } 201
    $memberId = $memberResponse.Data.id
    Assert ($memberResponse.Headers -match "/api/members/getMemberById/$memberId") 'Member Created response has Location'
    Assert ((Send GET "/api/members/getMemberById/$memberId").Data.name -eq 'Test Uyesi') 'Created member is readable'
    # Telefon ve uyelik baslangici: bicim, varsayilan gun ve gecersiz girisler.
    Assert ($memberResponse.Data.joinedOn -eq $today -and $null -eq $memberResponse.Data.phone) 'New member joins today by default'
    $withPhone = (Send PUT "/api/members/updateMember/$memberId" @{ name = 'Test Uyesi'; phone = '0500 (123) 45-67'; joinedOn = '2026-01-15' }).Data
    Assert ($withPhone.phone -eq '05001234567' -and $withPhone.joinedOn -eq '2026-01-15') 'Phone is stored without separators'
    $null = Send PUT "/api/members/updateMember/$memberId" @{ name = 'Test Uyesi'; phone = '12345' } 400
    $null = Send PUT "/api/members/updateMember/$memberId" @{ name = 'Test Uyesi'; joinedOn = '2999-01-01' } 400
    Assert ((Send GET "/api/members/getMemberSummary/$memberId").Data.phone -eq '05001234567') 'Rejected update keeps the phone'
    $null = Send PUT "/api/members/updateMember/$memberId" @{ name = 'Guncel Uye' }
    Assert (((Send GET '/api/members/getMembers').Data | Where-Object id -eq $memberId).name -eq 'Guncel Uye') 'Updated member is returned by list'
    # Aylik aidat uye formundan da yazilir; gonderilmezse kayitli tutar korunur.
    Assert ($memberResponse.Data.monthlyFee -eq 0) 'Member created without a fee starts at zero'
    $feeMember = (Send POST '/api/members/createMember' @{ name = 'Aidatli Uye'; monthlyFee = 1750.5 } 201).Data
    Assert ($feeMember.monthlyFee -eq 1750.5) 'Monthly fee is saved with the new member'
    Assert ((Send PUT "/api/members/updateMember/$($feeMember.id)" @{ name = 'Aidatli Uye' }).Data.monthlyFee -eq 1750.5) 'Update without a fee keeps it'
    Assert ((Send PUT "/api/members/updateMember/$($feeMember.id)" @{ name = 'Aidatli Uye'; monthlyFee = 1900 }).Data.monthlyFee -eq 1900) 'Member update changes the fee'
    $null = Send PUT "/api/members/updateMember/$($feeMember.id)" @{ name = 'Aidatli Uye'; monthlyFee = -1 } 400
    $null = Send POST '/api/members/createMember' @{ name = 'Aidatli Uye'; monthlyFee = 10.555 } 400
    Assert ((Send GET "/api/members/getMemberMonthlyFee/$($feeMember.id)").Data.monthlyFee -eq 1900) 'Rejected fee changes nothing'
    $null = Send DELETE "/api/members/deleteMember/$($feeMember.id)" $null 204
    $null = Send PUT "/api/members/updateMemberLessons/$memberId" @{ lessonTypeIds = @(1, 3) }
    $lessons = (Send GET "/api/members/getMemberLessons/$memberId").Data.lessons
    Assert ($lessons.Count -eq 2 -and $lessons[0].name -eq 'Boks') 'Enrollment replacement is readable with names'
    $null = Send PUT "/api/members/updateMemberMonthlyFee/$memberId" @{ monthlyFee = 2200 }
    Assert ((Send GET "/api/members/getMemberMonthlyFee/$memberId").Data.monthlyFee -eq 2200) 'Monthly fee update is readable'
    $due = (Send GET "/api/members/getMemberDue/$memberId/$period").Data
    Assert ($due.amount -eq 2200 -and -not $due.isPaid -and -not $due.isRecorded) 'Setting a monthly fee does not mark a period paid'
    $null = Send PUT "/api/members/updateMemberDue/$memberId/$period" @{ amount = 2200; isPaid = $true }
    $due = (Send GET "/api/members/getMemberDue/$memberId/$period").Data
    Assert ($due.isPaid -and $due.isRecorded -and $due.amount -eq 2200) 'Paid period is persisted and readable'
    $null = Send PUT "/api/members/updateMemberMonthlyFee/$memberId" @{ monthlyFee = 2500 }
    Assert ((Send GET "/api/members/getMemberDue/$memberId/$period").Data.amount -eq 2200) 'Fee changes preserve recorded period amount'
    Assert (-not (Send GET "/api/members/getMemberDue/$memberId/2000-01").Data.isPaid) 'Payment status is isolated by period'
    $null = Send PUT "/api/members/updateMemberDue/$memberId/$period" @{ amount = 2200; isPaid = $false }
    Assert (-not (Send GET "/api/members/getMemberDue/$memberId/$period").Data.isPaid) 'Payment status can be corrected to unpaid'
    $null = Send PUT "/api/members/updateMemberLessons/$memberId" @{ lessonTypeIds = @() }
    Assert ((Send GET "/api/members/getMemberLessons/$memberId").Data.lessons.Count -eq 0) 'Empty enrollment list removes registrations'
    $null = Send PUT '/api/trainers/updateTrainerFee/1' @{ hourlyFee = 725.50 }
    Assert ((Send GET '/api/trainers/getTrainerFee/1').Data.hourlyFee -eq 725.50) 'Trainer fee update is readable'
    Assert ((Send GET '/api/dashboard/getDashboardSummary').Data.members -eq 13) 'Dashboard count reflects member creation'

    # Ayni salon veya egitmen ayni tarih ve saatte ikinci oturuma yazilamaz.
    $busyRoom = (Send POST '/api/sessions/createSession' @{ date = $today; time = '11.45'; lessonTypeId = 1; roomId = 2; trainerId = 3 } 409).Data
    Assert ($busyRoom.detail -match '^Bu salonda ayn. tarih ve saatte') 'Busy room is explained'
    $busyTrainer = (Send POST '/api/sessions/createSession' @{ date = $today; time = '11.45'; lessonTypeId = 1; roomId = 1; trainerId = 1 } 409).Data
    Assert ($busyTrainer.detail -match '^Bu e.itmenin ayn. tarih ve saatte') 'Busy trainer is explained'
    $null = Send PUT '/api/sessions/updateSession/1' @{ date = $today; time = '11.45'; lessonTypeId = 1; roomId = 2; trainerId = 3 } 409
    Assert ((Send GET '/api/sessions/getSessionById/1').Data.time -eq '17.00') 'Rejected move keeps the session'
    $null = Send PUT "/api/sessions/updateSession/$sessionId" $sessionBody
    $freeId = (Send POST '/api/sessions/createSession' @{ date = $today; time = '11.45'; lessonTypeId = 1; roomId = 1; trainerId = 3 } 201).Data.id
    $null = Send DELETE "/api/sessions/deleteSession/$freeId" $null 204

    $sessionBody.time = '25.90'
    $null = Send POST '/api/sessions/createSession' $sessionBody 400
    $sessionBody.time = '12.30'; $sessionBody.roomId = 999
    $null = Send POST '/api/sessions/createSession' $sessionBody 400
    $null = Send POST '/api/sessions/createSession' @{} 400
    $null = Send POST '/api/members/createMember' @{ name = '   ' } 400
    $null = Send PUT "/api/members/updateMemberMonthlyFee/$memberId" @{ monthlyFee = -1 } 400
    $null = Send PUT "/api/members/updateMemberMonthlyFee/$memberId" @{ monthlyFee = 1.001 } 400
    $null = Send PUT '/api/trainers/updateTrainerFee/1' @{} 400
    $null = Send PUT "/api/members/updateMemberDue/$memberId/$period" @{ amount = 10 } 400
    $null = Send PUT "/api/members/updateMemberLessons/$memberId" @{ lessonTypeIds = @(999) } 400
    $null = Send PUT "/api/members/updateMemberLessons/$memberId" @{ lessonTypeIds = @(1, 1) } 400
    $null = Send GET "/api/members/getMemberDue/$memberId/2026-13" $null 400
    $null = Send GET '/api/sessions/getSessions?date=bad' $null 400
    $null = Send GET '/api/sessions/getSessions?roomId=-1' $null 400
    $null = Send GET '/api/sessions/getSessionById/999999' $null 404
    $null = Send GET '/api/members/getMemberById/999999' $null 404
    $null = Send GET '/api/trainers/getTrainerFee/999999' $null 404
    $null = Send GET '/api/sessions/getSessions?roomId=999999' $null 404
    $null = Send PUT '/api/members/updateMember/999999' @{ name = 'Missing Member' } 404
    $sessionBody.roomId = 1
    $null = Send PUT '/api/sessions/updateSession/999999' $sessionBody 404
    Assert ((Send GET "/api/sessions/getSessionById/$sessionId").Data.time -eq '11.45') 'Rejected writes did not alter session'
    Assert ((Send GET "/api/members/getMemberMonthlyFee/$memberId").Data.monthlyFee -eq 2500) 'Rejected writes did not alter fee'


    # --- Salonlar ---
    $roomResponse = Send POST '/api/rooms/createRoom' @{ name = '  Test Salonu  '; capacity = 2 } 201
    $roomId = $roomResponse.Data.id
    Assert ($roomResponse.Headers -match "/api/rooms/getRoomById/$roomId") 'Room Created response has Location'
    $room = (Send GET "/api/rooms/getRoomById/$roomId").Data
    Assert ($room.name -eq 'Test Salonu' -and $room.capacity -eq 2) 'Created room is readable with trimmed name'
    Assert ((Send GET '/api/dashboard/getDashboardSummary').Data.rooms -eq ($summary.rooms + 1)) 'Dashboard count reflects room creation'
    $null = Send POST '/api/rooms/createRoom' @{ name = 'TEST SALONU'; capacity = 5 } 409
    $null = Send POST '/api/rooms/createRoom' @{ name = '   '; capacity = 5 } 400
    $null = Send POST '/api/rooms/createRoom' @{ name = ('x' * 101); capacity = 5 } 400
    $null = Send POST '/api/rooms/createRoom' @{ name = 'Baska Salon'; capacity = 0 } 400
    $null = Send POST '/api/rooms/createRoom' @{ name = 'Baska Salon'; capacity = 201 } 400
    $null = Send POST '/api/rooms/createRoom' @{ name = 'Baska Salon' } 400
    $null = Send PUT "/api/rooms/updateRoom/$roomId" @{ name = 'ring salonu'; capacity = 2 } 409
    $null = Send PUT '/api/rooms/updateRoom/999999' @{ name = 'Yok'; capacity = 2 } 404
    Assert ((Send PUT "/api/rooms/updateRoom/$roomId" @{ name = 'test salonu'; capacity = 1 }).Data.capacity -eq 1) 'Room can keep its own name while the capacity changes'
    $null = Send GET '/api/rooms/getRoomById/999999' $null 404
    $null = Send DELETE '/api/rooms/deleteRoom/999999' $null 404

    # Oturumu olan salon silinmez; oturum baska salona tasininca silinir.
    $moveBody = @{ date = $today; time = '20.00'; lessonTypeId = 1; roomId = $roomId; trainerId = 1 }
    $moveId = (Send POST '/api/sessions/createSession' $moveBody 201).Data.id
    $roomConflict = (Send DELETE "/api/rooms/deleteRoom/$roomId" $null 409).Data
    Assert ($roomConflict.status -eq 409 -and $roomConflict.detail -match '^Bu salona ba.l. 1 oturum var\.') 'Blocked room delete explains how many sessions are linked'
    $null = Send GET "/api/rooms/getRoomById/$roomId"
    $moveBody.roomId = 2
    $null = Send PUT "/api/sessions/updateSession/$moveId" $moveBody
    $deletedRoom = Send DELETE "/api/rooms/deleteRoom/$roomId" $null 204
    Assert (-not $deletedRoom.Raw) 'Delete answers 204 without a body'
    $null = Send GET "/api/rooms/getRoomById/$roomId" $null 404
    Assert ((Send GET "/api/sessions/getSessionById/$moveId").Data.room -eq 'Tatami Salonu') 'Moved session survives the room delete'

    # --- Egitmenler ---
    $trainerResponse = Send POST '/api/trainers/createTrainer' @{ name = 'Ece'; hourlyFee = 480.5 } 201
    $trainerId = $trainerResponse.Data.id
    Assert ($trainerResponse.Headers -match "/api/trainers/getTrainerById/$trainerId") 'Trainer Created response has Location; same name is allowed'
    Assert ((Send GET "/api/trainers/getTrainerFee/$trainerId").Data.hourlyFee -eq 480.5) 'Created trainer keeps the fee'
    Assert ((Send PUT "/api/trainers/updateTrainer/$trainerId" @{ name = 'Yeni Egitmen' }).Data.name -eq 'Yeni Egitmen') 'Trainer name can be updated'
    Assert ((Send GET "/api/trainers/getTrainerById/$trainerId").Data.name -eq 'Yeni Egitmen' -and (Send GET "/api/trainers/getTrainerFee/$trainerId").Data.hourlyFee -eq 480.5) 'Trainer rename does not change the fee'
    Assert ((Send GET '/api/trainers/getTrainerById/1').Data.name -eq 'Ece') 'Trainer with the same name is untouched'
    $null = Send POST '/api/trainers/createTrainer' @{ name = ' '; hourlyFee = 1 } 400
    $null = Send POST '/api/trainers/createTrainer' @{ name = 'Ucretsiz' } 400
    $null = Send POST '/api/trainers/createTrainer' @{ name = 'Eksi'; hourlyFee = -1 } 400
    $null = Send PUT "/api/trainers/updateTrainer/$trainerId" @{} 400
    $null = Send PUT '/api/trainers/updateTrainer/999999' @{ name = 'Yok' } 404
    $null = Send GET '/api/trainers/getTrainerById/999999' $null 404
    $null = Send DELETE '/api/trainers/deleteTrainer/999999' $null 404
    $moveBody.trainerId = $trainerId
    $null = Send PUT "/api/sessions/updateSession/$moveId" $moveBody
    Assert ((Send DELETE "/api/trainers/deleteTrainer/$trainerId" $null 409).Data.detail -match '^Bu e.itmene ba.l. 1 oturum var\.') 'Trainer with a session cannot be deleted'
    $moveBody.trainerId = 1
    $null = Send PUT "/api/sessions/updateSession/$moveId" $moveBody
    $null = Send DELETE "/api/trainers/deleteTrainer/$trainerId" $null 204
    $null = Send GET "/api/trainers/getTrainerById/$trainerId" $null 404

    # --- Ders turleri --- (dotless = Turkce noktasiz kucuk i; ISI ile ayni ad sayilmali)
    $dotless = [string][char]0x131
    $lessonResponse = Send POST '/api/lesson-types/createLessonType' @{ name = "${dotless}s${dotless}" } 201
    $lessonTypeId = $lessonResponse.Data.id
    Assert ($lessonResponse.Headers -match "/api/lesson-types/getLessonTypeById/$lessonTypeId") 'Lesson type Created response has Location'
    Assert ((Send POST '/api/lesson-types/createLessonType' @{ name = 'ISI' } 409).Data.detail -match 'zaten var') 'Duplicate names are compared with Turkish letter rules'
    $null = Send POST '/api/lesson-types/createLessonType' @{ name = 'mma' } 409
    $null = Send POST '/api/lesson-types/createLessonType' @{ name = '' } 400
    $null = Send PUT "/api/lesson-types/updateLessonType/$lessonTypeId" @{ name = 'boks' } 409
    $null = Send PUT "/api/lesson-types/updateLessonType/$lessonTypeId" @{ name = 'Kick Boks' }
    Assert ((Send GET "/api/lesson-types/getLessonTypeById/$lessonTypeId").Data.name -eq 'Kick Boks') 'Lesson type rename is readable'
    $null = Send PUT '/api/lesson-types/updateLessonType/999999' @{ name = 'Yok' } 404
    $null = Send GET '/api/lesson-types/getLessonTypeById/999999' $null 404
    $null = Send DELETE '/api/lesson-types/deleteLessonType/999999' $null 404
    $null = Send PUT "/api/members/updateMemberLessons/$memberId" @{ lessonTypeIds = @($lessonTypeId) }
    Assert ((Send DELETE "/api/lesson-types/deleteLessonType/$lessonTypeId" $null 409).Data.detail -match '0 oturum ve 1 ') 'Lesson type chosen by a member cannot be deleted'
    $null = Send PUT "/api/members/updateMemberLessons/$memberId" @{ lessonTypeIds = @() }
    $null = Send DELETE "/api/lesson-types/deleteLessonType/$lessonTypeId" $null 204
    $null = Send GET "/api/lesson-types/getLessonTypeById/$lessonTypeId" $null 404

    # --- Tarih araligi ---
    $todayDate = [DateTime]::ParseExact($today, 'yyyy-MM-dd', [Globalization.CultureInfo]::InvariantCulture)
    function Day([int]$offset) { $todayDate.AddDays($offset).ToString('yyyy-MM-dd', [Globalization.CultureInfo]::InvariantCulture) }
    $range = Rows (Send GET "/api/sessions/getSessions?date=$(Day -1)&endDate=$(Day 1)")
    Assert (@($range | Where-Object { $_.id -in 1, 2, 3, 4 }).Count -eq 4) 'Date range includes its first and last day'
    $roomRange = Rows (Send GET "/api/sessions/getSessions?date=$(Day -1)&endDate=$(Day 1)&roomId=3")
    Assert ($roomRange.id -contains 3 -and @($roomRange | Where-Object roomId -ne 3).Count -eq 0) 'Date range works together with the room filter'
    $null = Send GET "/api/sessions/getSessions?date=$today&endDate=$(Day 61)"
    $null = Send GET "/api/sessions/getSessions?date=$today&endDate=$(Day 62)" $null 400
    $null = Send GET "/api/sessions/getSessions?date=$today&endDate=$(Day -1)" $null 400
    $null = Send GET "/api/sessions/getSessions?endDate=$today" $null 400

    # --- Ayni adli uyeler, katilim ve bekleme listesi ---
    $twinA = (Send POST '/api/members/createMember' @{ name = 'Ayni Isim' } 201).Data.id
    $twinB = (Send POST '/api/members/createMember' @{ name = 'Ayni Isim' } 201).Data.id
    $third = (Send POST '/api/members/createMember' @{ name = 'Ucuncu Uye' } 201).Data.id
    $smallRoom = (Send POST '/api/rooms/createRoom' @{ name = 'Iki Kisilik'; capacity = 2 } 201).Data.id
    $classId = (Send POST '/api/sessions/createSession' @{ date = $today; time = '21.00'; lessonTypeId = 1; roomId = $smallRoom; trainerId = 1 } 201).Data.id
    $added = Send POST "/api/sessions/addSessionMember/$classId" @{ memberId = $twinA } 201
    Assert ($added.Headers -match "/api/sessions/getSessionMembers/$classId" -and $added.Data.sessionId -eq $classId -and $added.Data.capacity -eq 2) 'Registration answers with the session members and Location'
    $null = Send POST "/api/sessions/addSessionMember/$classId" @{ memberId = $twinB } 201
    $full = (Send POST "/api/sessions/addSessionMember/$classId" @{ memberId = $third } 201).Data
    Assert (($full.members.memberId -join ',') -eq "$twinA,$twinB,$third" -and ($full.members.isWaiting -join ',') -eq 'False,False,True') 'Member after the capacity waits, in registration order'
    $null = Send POST "/api/sessions/addSessionMember/$moveId" @{ memberId = $twinB } 201
    $null = Send POST "/api/sessions/addSessionMember/$classId" @{ memberId = $twinA } 409
    $null = Send POST "/api/sessions/addSessionMember/$classId" @{ memberId = 999999 } 400
    $null = Send POST "/api/sessions/addSessionMember/$classId" @{} 400
    $null = Send POST '/api/sessions/addSessionMember/999999' @{ memberId = $twinA } 404
    $null = Send GET '/api/sessions/getSessionMembers/999999' $null 404
    $null = Send DELETE "/api/sessions/removeSessionMember/$classId/1" $null 404
    $null = Send DELETE "/api/sessions/removeSessionMember/999999/1" $null 404
    $null = Send DELETE "/api/sessions/removeSessionMember/$classId/$twinB" $null 204
    $after = (Send GET "/api/sessions/getSessionMembers/$classId").Data
    Assert (($after.members.memberId -join ',') -eq "$twinA,$third" -and ($after.members.isWaiting -join ',') -eq 'False,False') 'Waiting member moves up when someone leaves'
    Assert ((Send GET "/api/members/getMemberById/$twinB").Data.id -eq $twinB) 'Removing a registration keeps the member'
    Assert ((Send GET "/api/sessions/getSessionById/$classId").Data.memberCount -eq 2) 'Removing a registration keeps the session'
    Assert (@((Send GET "/api/sessions/getSessionMembers/$moveId").Data.members.memberId) -contains $twinB) 'Removing a registration keeps the registrations in other sessions'
    $null = Send POST "/api/sessions/addSessionMember/$classId" @{ memberId = $twinB } 201

    # Ayni adli iki uyeden yalnizca secilen kimlik, kendi kayitlariyla silinir.
    foreach ($twin in $twinA, $twinB) {
        $null = Send PUT "/api/members/updateMemberLessons/$twin" @{ lessonTypeIds = @(1, 2) }
        $null = Send POST "/api/members/createMemberDue/$twin" @{ period = $period; amount = 900; isPaid = $false } 201
    }
    $null = Send DELETE "/api/members/deleteMember/$twinB" $null 204
    $null = Send GET "/api/members/getMemberById/$twinB" $null 404
    $null = Send DELETE "/api/members/deleteMember/$twinB" $null 404
    Assert ((Send GET "/api/members/getMemberById/$twinA").Data.name -eq 'Ayni Isim') 'Other member with the same name is still there'
    Assert ((Send GET "/api/members/getMemberLessons/$twinA").Data.lessons.Count -eq 2 -and (Send GET "/api/members/getMemberDue/$twinA/$period").Data.isRecorded) 'Other member keeps lessons and dues'
    Assert (((Send GET "/api/sessions/getSessionMembers/$classId").Data.members.memberId -join ',') -eq "$twinA,$third") 'Only the deleted member left the session'
    Assert (@((Rows (Send GET "/api/members/getDues?period=$period")) | Where-Object memberId -eq $twinB).Count -eq 0) 'Unpaid dues of the deleted member are gone'

    # --- Aidat listesi ve odeme gunu ---
    $null = Send GET '/api/members/getDues?period=2026-13' $null 400
    $null = Send GET '/api/members/getDues?isPaid=belki' $null 400
    $null = Send POST "/api/members/createMemberDue/$third" @{ period = $period; isPaid = $false } 400
    $null = Send PUT "/api/members/updateMemberMonthlyFee/$third" @{ monthlyFee = 1250.75 }
    $dueResponse = Send POST "/api/members/createMemberDue/$third" @{ period = '2001-02'; isPaid = $false } 201
    Assert ($dueResponse.Headers -match "/api/members/getMemberDue/$third/2001-02" -and $dueResponse.Data.amount -eq 1250.75 -and $null -eq $dueResponse.Data.paidOn) 'Due without an amount uses the monthly fee and has Location'
    Assert ((Send POST "/api/members/createMemberDue/$third" @{ period = '2001-02'; amount = 5; isPaid = $true } 409).Data.detail -match '2001-02') 'Second due for the same period is rejected'
    $null = Send POST '/api/members/createMemberDue/999999' @{ period = $period; amount = 5; isPaid = $true } 404
    $null = Send POST "/api/members/createMemberDue/$third" @{ period = '2026-13'; amount = 5; isPaid = $true } 400
    $null = Send POST "/api/members/createMemberDue/$third" @{ period = $period; amount = -1; isPaid = $true } 400
    $null = Send POST "/api/members/createMemberDue/$third" @{ period = $period; amount = 5 } 400
    Assert ((Send PUT "/api/members/updateMemberDue/$third/2001-02" @{ amount = 100; isPaid = $true }).Data.paidOn -eq $today) 'Pending due becomes paid with today as payment date'
    # Ornek 3. uyenin odemesi 10 gun oncedir; tutar duzeltmesi odeme gununu degistirmemeli.
    $oldPaidOn = (Send GET "/api/members/getMemberDue/3/$period").Data.paidOn
    Assert ($oldPaidOn -eq (Day -10)) 'Seed payment of member 3 is ten days old'
    Assert ((Send PUT "/api/members/updateMemberDue/3/$period" @{ amount = 1800; isPaid = $true }).Data.paidOn -eq $oldPaidOn) 'Already paid due keeps its old payment date'
    Assert ($null -eq (Send PUT "/api/members/updateMemberDue/$third/2001-02" @{ amount = 100; isPaid = $false }).Data.paidOn) 'Unpaid due has no payment date'
    Assert (@((Rows (Send GET '/api/members/getDues?period=2001-02&isPaid=false'))).Count -eq 1 -and @((Rows (Send GET '/api/members/getDues?period=2001-02&isPaid=true'))).Count -eq 0) 'Due filters work together'
    $null = Send DELETE "/api/members/deleteMemberDue/$third/2001-02" $null 204
    $null = Send DELETE "/api/members/deleteMemberDue/$third/2001-02" $null 404
    $null = Send DELETE "/api/members/deleteMemberDue/$third/2001-13" $null 400
    $null = Send DELETE '/api/members/deleteMemberDue/999999/2001-02' $null 404

    # --- Tahsilat raporu: 1000 odenmis + 1000 bekleyen ornegi ---
    $before = (Send GET '/api/reports/getCollectionReport').Data
    Assert ($before.date -eq $today -and $before.currency -eq 'TRY' -and $before.trend.Count -eq 6 -and $before.trend[5].month -eq $period) 'Report defaults to today and ends the trend with this month'
    Assert ($before.trend[5].total -eq $before.month.total) 'Last trend month equals the monthly total'
    $null = Send POST "/api/members/createMemberDue/$third" @{ period = '2001-03'; amount = 1000; isPaid = $true } 201
    $null = Send POST "/api/members/createMemberDue/$third" @{ period = '2001-04'; amount = 1000; isPaid = $false } 201
    $report = (Send GET "/api/reports/getCollectionReport?date=$today").Data
    Assert ($report.month.total - $before.month.total -eq 1000 -and $report.month.count - $before.month.count -eq 1) 'Monthly collection grows by exactly the paid 1000'
    Assert ($report.week.total - $before.week.total -eq 1000 -and $report.week.count - $before.week.count -eq 1) 'Weekly collection grows by exactly the paid 1000'
    Assert ($report.pending.total - $before.pending.total -eq 1000 -and $report.pending.count - $before.pending.count -eq 1) 'Pending grows by exactly the unpaid 1000'
    Assert ($report.payments.Count -eq $report.month.count -and ($report.payments.amount | Measure-Object -Sum).Sum -eq $report.month.total) 'Payment rows match the monthly total'
    Assert ($report.pendingDues.Count -eq $report.pending.count -and ($report.pendingDues.amount | Measure-Object -Sum).Sum -eq $report.pending.total) 'Pending rows match the pending total'
    Assert ($report.pendingDues[0].period -eq '2001-04' -and $report.payments[0].paidOn -eq $today) 'Pending is ordered by period, payments by newest day'
    $weekStart = [DateTime]::ParseExact($report.week.start, 'yyyy-MM-dd', [Globalization.CultureInfo]::InvariantCulture)
    Assert ($weekStart.DayOfWeek -eq 'Monday' -and $report.week.start -le $today -and $report.week.end -ge $today) 'Report week starts on Monday and contains the day'
    $sunday = (Send GET '/api/reports/getCollectionReport?date=2024-03-03').Data
    Assert ($sunday.week.start -eq '2024-02-26' -and $sunday.week.end -eq '2024-03-03' -and $sunday.month.start -eq '2024-03-01' -and $sunday.month.end -eq '2024-03-31') 'Sunday belongs to the week that began on Monday'
    Assert (($sunday.trend.month -join ',') -eq '2023-10,2023-11,2023-12,2024-01,2024-02,2024-03' -and ($sunday.trend.total | Measure-Object -Sum).Sum -eq 0 -and $sunday.month.count -eq 0) 'Months without payments are shown as 0'
    $null = Send GET '/api/reports/getCollectionReport?date=9999-12-20'
    $null = Send GET '/api/reports/getCollectionReport?date=9999-12-31' $null 400
    $null = Send GET '/api/reports/getCollectionReport?date=0001-01-01' $null 400
    $null = Send GET '/api/reports/getCollectionReport?date=bad' $null 400

    # Gecmis hafta, ay ve egilim: ayni toplamlar aidat listesinden bagimsiz olarak hesaplanip karsilastirilir.
    $paidDues = @((Rows (Send GET '/api/members/getDues?isPaid=true')))
    Assert (@($paidDues | Where-Object { $_.paidOn -lt $today }).Count -ge 1) 'Seed has payments made before today'
    foreach ($day in @(@($paidDues.paidOn) + @(Day -31) | Sort-Object -Unique)) {
        $past = (Send GET "/api/reports/getCollectionReport?date=$day").Data
        foreach ($part in 'week', 'month') {
            $inPart = @($paidDues | Where-Object { $_.paidOn -ge $past.$part.start -and $_.paidOn -le $past.$part.end })
            $sum = [decimal]0; foreach ($row in $inPart) { $sum += $row.amount }
            Assert ($past.$part.total -eq $sum -and $past.$part.count -eq $inPart.Count) "Report $part of $day equals the listed payments"
        }
        $wrong = @($past.trend | Where-Object { $month = $_.month; $sum = [decimal]0; foreach ($row in $paidDues) { if ($row.paidOn.StartsWith($month)) { $sum += $row.amount } }; $_.total -ne $sum })
        Assert ($wrong.Count -eq 0) "Trend of $day equals the listed payments"
    }

    # --- Uye ozeti ---
    # 4. oturum dundur; ozetin gecmisi gostermedigi ancak boyle bir kayitla anlasilir.
    $null = Send POST '/api/sessions/addSessionMember/4' @{ memberId = 4 } 201
    $card = (Send GET '/api/members/getMemberSummary/4').Data
    $cardDues = @((Rows (Send GET '/api/members/getDues')) | Where-Object memberId -eq 4)
    $cardPending = [decimal]0; foreach ($row in $cardDues) { if (-not $row.isPaid) { $cardPending += $row.amount } }
    Assert ($card.id -eq 4 -and $card.lessons.Count -ge 1 -and $card.dues.Count -eq $cardDues.Count -and $card.pendingTotal -eq $cardPending -and $card.pendingCount -eq @($cardDues | Where-Object { -not $_.isPaid }).Count) 'Member summary matches lessons and dues'
    $cardSession = $card.upcomingSessions | Where-Object sessionId -eq 1
    Assert ($cardSession.isWaiting -and $cardSession.room -eq 'Ring Salonu' -and $cardSession.time -eq '17.00') 'Member summary shows the waiting place of member 4'
    $firstCard = (Send GET '/api/members/getMemberSummary/1').Data
    $firstPaid = [decimal]0; foreach ($row in $paidDues) { if ($row.memberId -eq 1) { $firstPaid += $row.amount } }
    Assert ($firstPaid -gt 0 -and $firstCard.paidTotal -eq $firstPaid) 'Member summary adds up the paid dues'
    $firstSession = $firstCard.upcomingSessions | Where-Object sessionId -eq 1
    Assert ($firstSession.sessionId -eq 1 -and -not $firstSession.isWaiting) 'First member of the same session is not waiting'
    Assert (@($card.upcomingSessions | Where-Object { $_.date -lt $today }).Count -eq 0) 'Member summary has no past sessions'
    $null = Send DELETE '/api/sessions/removeSessionMember/4/4' $null 204
    $null = Send GET '/api/members/getMemberSummary/999999' $null 404

    # --- Toplu aidat ---
    $everyone = Rows (Send GET '/api/members/getMembers')
    $withFee = @($everyone | Where-Object { $_.monthlyFee -gt 0 })
    $feeSum = [decimal]0; foreach ($row in $withFee) { $feeSum += $row.monthlyFee }
    $firstMember = $withFee[0]
    $null = Send POST "/api/members/createMemberDue/$($firstMember.id)" @{ period = '2003-05'; amount = 5; isPaid = $false } 201
    $bulk = (Send POST '/api/members/createPeriodDues' @{ period = '2003-05' }).Data
    Assert ($bulk.created -eq $withFee.Count - 1 -and $bulk.alreadyRecorded -eq 1 -and $bulk.withoutFee -eq $everyone.Count - $withFee.Count -and $bulk.createdTotal -eq $feeSum - $firstMember.monthlyFee) 'Bulk dues create one pending record for every other member with a fee'
    $bulkRows = Rows (Send GET '/api/members/getDues?period=2003-05')
    Assert ($bulkRows.Count -eq $withFee.Count -and @($bulkRows | Where-Object isPaid).Count -eq 0) 'Bulk dues are pending'
    Assert (($bulkRows | Where-Object memberId -eq $firstMember.id).amount -eq 5) 'Bulk dues keep the existing record'
    Assert ((Send POST '/api/members/createPeriodDues' @{ period = '2003-05' }).Data.created -eq 0) 'Bulk dues can be repeated without duplicates'
    foreach ($row in $bulkRows) { $null = Send DELETE "/api/members/deleteMemberDue/$($row.memberId)/2003-05" $null 204 }
    $null = Send POST '/api/members/createPeriodDues' @{ period = '2003-13' } 400
    $null = Send POST '/api/members/createPeriodDues' @{} 400

    # --- Hafta kopyalama ve doluluk raporu ---
    $weekA = (Send POST '/api/sessions/createSession' @{ date = '2003-06-02'; time = '10.00'; lessonTypeId = 1; roomId = 1; trainerId = 1 } 201).Data.id
    $weekB = (Send POST '/api/sessions/createSession' @{ date = '2003-06-08'; time = '11.00'; lessonTypeId = 2; roomId = 2; trainerId = 2 } 201).Data.id
    $weekC = (Send POST '/api/sessions/createSession' @{ date = '2003-06-09'; time = '10.00'; lessonTypeId = 3; roomId = 1; trainerId = 3 } 201).Data.id
    foreach ($id in 1..4) { $null = Send POST "/api/sessions/addSessionMember/$weekA" @{ memberId = $id } 201 }
    $null = Send POST "/api/sessions/addSessionMember/$weekB" @{ memberId = 5 } 201
    # Yalnizca egitmeni cakisan ikili: ayni saat, farkli salon.
    $weekD = (Send POST '/api/sessions/createSession' @{ date = '2003-06-03'; time = '10.00'; lessonTypeId = 1; roomId = 3; trainerId = 1 } 201).Data.id
    $weekE = (Send POST '/api/sessions/createSession' @{ date = '2003-06-10'; time = '10.00'; lessonTypeId = 1; roomId = 2; trainerId = 1 } 201).Data.id
    $copy = (Send POST '/api/sessions/copyWeek' @{ sourceDate = '2003-06-04'; targetDate = '2003-06-15' }).Data
    Assert ($copy.sourceStart -eq '2003-06-02' -and $copy.targetStart -eq '2003-06-09' -and $copy.copied -eq 1 -and $copy.skipped -eq 2) 'Week copy skips a busy room and a busy trainer and finds both Mondays'
    $target = Rows (Send GET '/api/sessions/getSessions?date=2003-06-09&endDate=2003-06-15')
    Assert ($target.Count -eq 3 -and $target[0].id -eq $weekC -and $target[1].id -eq $weekE -and $target[2].date -eq '2003-06-15' -and $target[2].time -eq '11.00' -and $target[2].roomId -eq 2 -and $target[2].lessonTypeId -eq 2 -and $target[2].trainer -eq 'Deniz' -and $target[2].memberCount -eq 0) 'Copied session keeps weekday and time, without registrations'
    Assert ((Send POST '/api/sessions/copyWeek' @{ sourceDate = '2003-06-04'; targetDate = '2003-06-15' }).Data.copied -eq 0) 'Repeating the week copy adds nothing'
    $null = Send POST '/api/sessions/copyWeek' @{ sourceDate = '2003-06-02'; targetDate = '2003-06-08' } 400
    $null = Send POST '/api/sessions/copyWeek' @{ sourceDate = '2003-07-02'; targetDate = '2003-06-08' } 400
    $null = Send POST '/api/sessions/copyWeek' @{ sourceDate = '2003-06-02' } 400
    $null = Send POST '/api/sessions/copyWeek' @{ sourceDate = '2003-06-02'; targetDate = '9999-12-31' } 400
    $null = Send POST '/api/sessions/copyWeek' @{ sourceDate = '2003-06-02'; targetDate = '0001-01-03' } 400
    $use = (Send GET '/api/reports/getOccupancyReport?date=2003-06-02&endDate=2003-06-08').Data
    Assert ($use.total.sessions -eq 3 -and $use.total.capacity -eq 23 -and $use.total.seated -eq 4 -and $use.total.waiting -eq 1 -and $use.total.rate -eq 17) 'Occupancy counts seats and waiting members separately'
    $ring = $use.rooms | Where-Object name -eq 'Ring Salonu'
    Assert ($ring.rate -eq 100 -and $ring.waiting -eq 1 -and ($use.rooms | Where-Object name -eq 'Kafes Salonu').rate -eq 0) 'Full room is 100 percent and empty room is 0'
    $mma = $use.lessons | Where-Object name -eq 'MMA'
    Assert (($use.lessons | Where-Object name -eq 'Boks').sessions -eq 2 -and ($use.lessons | Where-Object name -eq 'Jiu Jitsu').sessions -eq 1 -and $null -ne $mma -and $mma.sessions -eq 0) 'Occupancy is grouped by lesson and lists an unused lesson'
    $thisWeek = (Send GET '/api/reports/getOccupancyReport').Data
    Assert ($thisWeek.start -le $today -and $thisWeek.end -ge $today -and $thisWeek.start -eq $report.week.start -and $thisWeek.end -eq $report.week.end) 'Occupancy defaults to this week'
    $null = Send GET '/api/reports/getOccupancyReport?endDate=2003-06-08' $null 400
    $null = Send GET '/api/reports/getOccupancyReport?date=2003-06-08&endDate=2003-06-02' $null 400
    $null = Send GET '/api/reports/getOccupancyReport?date=2003-06-01&endDate=2003-09-01' $null 400
    foreach ($id in @($weekA, $weekB, $weekD) + @($target.id)) { $null = Send DELETE "/api/sessions/deleteSession/$id" $null 204 }

    # Odenmis aidati olan uye silinmez; kayit silinince silinebilir.
    Assert ((Send DELETE "/api/members/deleteMember/$third" $null 409).Data.detail -match '^Bu .yenin 1 .denmi. aidat kayd. var\.') 'Member with a paid due cannot be deleted'
    Assert ((Send GET "/api/members/getMemberDue/$third/2001-04").Data.isRecorded) 'Blocked member delete removes nothing'
    $null = Send DELETE "/api/members/deleteMemberDue/$third/2001-03" $null 204
    $null = Send DELETE "/api/members/deleteMember/$third" $null 204
    $reportEnd = (Send GET '/api/reports/getCollectionReport').Data
    Assert ($reportEnd.month.total -eq $before.month.total -and $reportEnd.pending.total -eq $before.pending.total) 'Deleting the example dues restores the report'

    # --- Ayni anda gelen istekler ---
    $sameMember = @(1..8 | ForEach-Object { @{ method = 'POST'; path = "/api/sessions/addSessionMember/$moveId"; body = @{ memberId = $twinA } } })
    $codes = SendTogether $sameMember
    Assert (@($codes | Where-Object { $_ -eq 201 }).Count -eq 1 -and @($codes | Where-Object { $_ -eq 409 }).Count -eq 7) 'Eight simultaneous registrations create exactly one'
    $sameSlot = @(1..8 | ForEach-Object { @{ method = 'POST'; path = '/api/sessions/createSession'; body = @{ date = '2002-02-02'; time = '10.00'; lessonTypeId = 1; roomId = 1; trainerId = 1 } } })
    $codes = SendTogether $sameSlot
    Assert (@($codes | Where-Object { $_ -eq 201 }).Count -eq 1 -and @($codes | Where-Object { $_ -eq 409 }).Count -eq 7) 'Eight simultaneous sessions in one slot create exactly one'
    $slotId = @((Rows (Send GET '/api/sessions/getSessions?date=2002-02-02')))[0].id
    $null = Send DELETE "/api/sessions/deleteSession/$slotId" $null 204
    $sameRoom = @(1..8 | ForEach-Object { @{ method = 'POST'; path = '/api/rooms/createRoom'; body = @{ name = 'Yaris Salonu'; capacity = 4 } } })
    $codes = SendTogether $sameRoom
    Assert (@($codes | Where-Object { $_ -eq 201 }).Count -eq 1 -and @($codes | Where-Object { $_ -eq 409 }).Count -eq 7) 'Eight simultaneous rooms with one name create exactly one'
    $raceRoom = ((Rows (Send GET '/api/rooms/getRooms')) | Where-Object name -eq 'Yaris Salonu').id
    $null = Send DELETE "/api/rooms/deleteRoom/$raceRoom" $null 204
    $raceFailures = 0
    foreach ($round in 1..10) {
        $raceMember = (Send POST '/api/members/createMember' @{ name = 'Yaris Uyesi' } 201).Data.id
        $null = Send POST "/api/members/createMemberDue/$raceMember" @{ period = '2002-01'; amount = 10; isPaid = $false } 201
        $codes = SendTogether @(
            @{ method = 'DELETE'; path = "/api/members/deleteMember/$raceMember" },
            @{ method = 'PUT'; path = "/api/members/updateMemberDue/$raceMember/2002-01"; body = @{ amount = 10; isPaid = $true } })
        $rows = @((Rows (Send GET '/api/members/getDues?period=2002-01')) | Where-Object memberId -eq $raceMember)
        # Ya uye silinir ve aidati kalmaz ya da odeme kaydedilir ve uye korunur.
        $memberWon = $codes[0] -eq 409 -and $codes[1] -eq 200 -and $rows.Count -eq 1 -and $rows[0].isPaid
        $deleteWon = $codes[0] -eq 204 -and $codes[1] -in 404, 409 -and $rows.Count -eq 0
        if (-not ($memberWon -or $deleteWon)) { $raceFailures++; Write-Host "Race result: $($codes -join ',') rows=$($rows.Count)" }
        if ($rows.Count) {
            $null = Send DELETE "/api/members/deleteMemberDue/$raceMember/2002-01" $null 204
            $null = Send DELETE "/api/members/deleteMember/$raceMember" $null 204
        }
    }
    Assert ($raceFailures -eq 0) 'Paying and deleting at the same time never loses a paid due'

    # --- Oturum silme ---
    $null = Send DELETE "/api/sessions/deleteSession/$classId" $null 204
    $null = Send DELETE "/api/sessions/deleteSession/$classId" $null 404
    $null = Send GET "/api/sessions/getSessionMembers/$classId" $null 404
    Assert ((Send GET "/api/members/getMemberById/$twinA").Data.id -eq $twinA) 'Deleting a session keeps its members'
    $null = Send DELETE "/api/rooms/deleteRoom/$smallRoom" $null 204
    $null = Send DELETE "/api/members/deleteMember/$twinA" $null 204
    $null = Send DELETE "/api/sessions/deleteSession/$moveId" $null 204
    $end = (Send GET '/api/dashboard/getDashboardSummary').Data
    Assert ($end.rooms -eq $summary.rooms -and $end.trainers -eq $summary.trainers -and $end.members -eq ($summary.members + 1)) 'New feature checks clean up their own records'

    $swagger = Send GET '/swagger/index.html'
    Assert ($swagger.Raw -match 'Swagger UI') 'Swagger UI HTML is served'
    $null = Send GET '/swagger/swagger-ui-bundle.js'
    $null = Send GET '/swagger/swagger-ui.css'
    $spec = (Send GET '/swagger/v1/swagger.json').Data
    Assert ($null -ne $spec.paths.'/api/dashboard/getDashboardSummary'.get -and $null -ne $spec.paths.'/api/sessions/createSession'.post) 'Swagger documents read and write routes'
    $codesOf = { param($path, $verb) @($spec.paths.$path.$verb.responses.PSObject.Properties.Name) -join ',' }
    Assert ((& $codesOf '/api/rooms/deleteRoom/{id}' 'delete') -eq '204,400,404,409,503') 'Swagger lists the delete status codes'
    Assert ((& $codesOf '/api/rooms/createRoom' 'post') -eq '201,400,409,503') 'Swagger lists the create status codes'
    Assert ((& $codesOf '/api/sessions/copyWeek' 'post') -eq '200,400,409,503') 'Swagger lists 200 for bulk operations'
    Assert ((& $codesOf '/api/sessions/getSessions' 'get') -match '404') 'Swagger lists 404 for an unknown room filter'
    Assert ($null -ne $spec.paths.'/api/rooms/createRoom'.post.responses.'201'.content) 'Swagger keeps the created body schema'
    $expectedOperations = @(
        'GET /api/dashboard/getDashboardSummary',
        'GET /api/members/getMembers',
        'GET /api/members/getMemberById/{id}',
        'POST /api/members/createMember',
        'PUT /api/members/updateMember/{id}',
        'GET /api/members/getMemberLessons/{id}',
        'PUT /api/members/updateMemberLessons/{id}',
        'GET /api/members/getMemberMonthlyFee/{id}',
        'PUT /api/members/updateMemberMonthlyFee/{id}',
        'GET /api/members/getMemberDue/{id}/{period}',
        'PUT /api/members/updateMemberDue/{id}/{period}',
        'GET /api/sessions/getTodaySessions',
        'GET /api/sessions/getSessions',
        'GET /api/sessions/getSessionById/{id}',
        'POST /api/sessions/createSession',
        'PUT /api/sessions/updateSession/{id}',
        'GET /api/rooms/getRooms',
        'GET /api/trainers/getTrainers',
        'GET /api/trainers/getTrainerFee/{id}',
        'PUT /api/trainers/updateTrainerFee/{id}',
        'GET /api/lesson-types/getLessonTypes',
        'DELETE /api/members/deleteMember/{id}',
        'GET /api/members/getDues',
        'POST /api/members/createMemberDue/{id}',
        'DELETE /api/members/deleteMemberDue/{id}/{period}',
        'GET /api/rooms/getRoomById/{id}',
        'POST /api/rooms/createRoom',
        'PUT /api/rooms/updateRoom/{id}',
        'DELETE /api/rooms/deleteRoom/{id}',
        'GET /api/trainers/getTrainerById/{id}',
        'POST /api/trainers/createTrainer',
        'PUT /api/trainers/updateTrainer/{id}',
        'DELETE /api/trainers/deleteTrainer/{id}',
        'GET /api/lesson-types/getLessonTypeById/{id}',
        'POST /api/lesson-types/createLessonType',
        'PUT /api/lesson-types/updateLessonType/{id}',
        'DELETE /api/lesson-types/deleteLessonType/{id}',
        'DELETE /api/sessions/deleteSession/{id}',
        'GET /api/sessions/getSessionMembers/{id}',
        'POST /api/sessions/addSessionMember/{id}',
        'PUT /api/sessions/updateAttendance/{id}/{memberId}',
        'DELETE /api/sessions/removeSessionMember/{id}/{memberId}',
        'GET /api/reports/getCollectionReport',
        'GET /api/reports/getOccupancyReport',
        'GET /api/reports/getTrainerEarnings',
        'GET /api/members/getMemberSummary/{id}',
        'POST /api/members/createPeriodDues',
        'POST /api/sessions/copyWeek'
    )
    $actualOperations = @(foreach ($path in $spec.paths.PSObject.Properties) {
        foreach ($operation in $path.Value.PSObject.Properties) {
            "$($operation.Name.ToUpperInvariant()) $($path.Name)"
        }
    })
    Assert ($actualOperations.Count -eq 48 -and -not (Compare-Object $expectedOperations $actualOperations)) 'Swagger exposes only the 48 descriptive operations'
    $legacyOperations = @(
        'GET /api/dashboard/summary',
        'GET /api/members',
        'GET /api/members/1',
        'POST /api/members',
        'PUT /api/members/1',
        'GET /api/members/1/lessons',
        'PUT /api/members/1/lessons',
        'GET /api/members/1/monthly-fee',
        'PUT /api/members/1/monthly-fee',
        'GET /api/members/1/dues/2026-12',
        'PUT /api/members/1/dues/2026-12',
        'GET /api/sessions/today',
        'GET /api/sessions',
        'GET /api/sessions/1',
        'POST /api/sessions',
        'PUT /api/sessions/1',
        'GET /api/rooms',
        'GET /api/trainers',
        'GET /api/trainers/1/fee',
        'PUT /api/trainers/1/fee',
        'GET /api/lesson-types'
    )
    foreach ($legacy in $legacyOperations) {
        $method, $path = $legacy -split ' ', 2
        $null = Send $method $path $null 404
    }
    $cors = Send OPTIONS '/api/members/updateMember/1' $null 204 'http://localhost:5173'
    Assert ($cors.Headers -match 'Access-Control-Allow-Origin: http://localhost:5173') 'Configured React origin is allowed'
    $corsDelete = Send OPTIONS '/api/members/deleteMember/1' $null 204 'http://localhost:5173' 'DELETE'
    Assert ($corsDelete.Headers -match 'Access-Control-Allow-Origin: http://localhost:5173' -and $corsDelete.Headers -match 'Access-Control-Allow-Methods:.*DELETE') 'React origin may send DELETE'
    $blocked = Send GET '/api/dashboard/getDashboardSummary' $null 200 'https://untrusted.example'
    Assert ($blocked.Headers -notmatch 'Access-Control-Allow-Origin') 'Other origins get no CORS permission'
    Write-Output "SUCCESS: $script:checks checks passed. Memory resets on restart; Postgres persists test changes."
} finally {
    $client.Dispose()
}
