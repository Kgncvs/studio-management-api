-- İsteğe bağlı: bugünden başlayan beş haftalık ders programı, üyeler, kayıtlar ve aidatlar. Hepsi uydurmadır.
-- 04_ek_ozellikler.sql sonrasında, yönetici (postgres) rolüyle çalıştırın.
-- Kayıt silmez, dolu bilgiyi değiştirmez. Program eskiyince yeniden çalıştırın: eksik günler eklenir, var olanlar atlanır.
BEGIN;

-- 1) Yeni üyeler. Aynı adda üye varsa yeniden eklenmez.
INSERT INTO studio.members (name, monthly_fee, phone, joined_on)
    SELECT sample.name, sample.fee, sample.phone, sample.joined_on
    FROM (VALUES
        ('Kerem Aksoy', 1800, '05000000013', DATE '2026-11-02'),
        ('Buse Karaca', 2200, '05000000014', DATE '2026-11-09'),
        ('Tolga Erdem', 1800, '05000000015', DATE '2026-11-16'),
        ('Melis Tunç', 2200, '05000000016', DATE '2026-11-23'),
        ('Hakan Yalçın', 1800, '05000000017', DATE '2026-12-01'),
        ('Ceren Uslu', 1500, '05000000018', DATE '2026-12-07'),
        ('Barış Keskin', 2200, '05000000019', DATE '2026-12-14'),
        ('Nazlı Önal', 1500, '05000000020', DATE '2026-12-21')
    ) AS sample(name, fee, phone, joined_on)
    WHERE NOT EXISTS (SELECT 1 FROM studio.members m WHERE m.name = sample.name)
    ORDER BY sample.phone;

-- 2) İlk örnek üyelerin boş telefon ve başlangıç tarihi. Adı değişmiş veya bilgisi dolu üye değişmez.
UPDATE studio.members m
    SET phone = '050000000' || lpad(m.id::text, 2, '0'), joined_on = DATE '2026-09-01' + (m.id - 1) * 5
    FROM (VALUES (4, 'Elif Yıldız'), (5, 'Gökhan Öztürk'), (6, 'Zeynep Çelik'), (7, 'İrem Doğan'), (8, 'Emre Koç'),
        (9, 'Ayşe Güneş'), (10, 'Derya Arslan'), (11, 'Onur Kaplan'), (12, 'Çiğdem Polat')) AS sample(id, name)
    WHERE m.id = sample.id AND m.name = sample.name AND m.phone IS NULL AND m.joined_on IS NULL;

-- 3) Dersi olmayan üyeye bir ders türü.
INSERT INTO studio.enrollments (member_id, lesson_type_id)
    SELECT m.id, l.id FROM studio.members m JOIN studio.lesson_types l ON l.id = (m.id - 1) % 3 + 1
    WHERE NOT EXISTS (SELECT 1 FROM studio.enrollments e WHERE e.member_id = m.id);

-- 4) Haftalık program (1 pazartesi, 6 cumartesi), bugünden başlayarak 35 gün.
-- Salonu veya eğitmeni o saatte dolu olan ders atlanır (ON CONFLICT).
INSERT INTO studio.sessions (session_date, start_time, lesson_type_id, room_id, trainer_id, duration_minutes)
    SELECT day::date, plan.start_time, l.id, r.id, t.id, plan.minutes
    FROM (SELECT (CURRENT_TIMESTAMP AT TIME ZONE 'Europe/Istanbul')::date AS today_date) AS today
    CROSS JOIN generate_series(today_date::timestamp, today_date::timestamp + interval '34 days', interval '1 day') AS day
    JOIN (VALUES
        (1, TIME '17:00', 'Boks', 'Ring Salonu', 'Ece', 60),
        (1, TIME '18:00', 'Jiu Jitsu', 'Tatami Salonu', 'Deniz', 60),
        (1, TIME '19:30', 'MMA', 'Kafes Salonu', 'Ada', 90),
        (2, TIME '10:00', 'MMA', 'Kafes Salonu', 'Ada', 60),
        (2, TIME '18:00', 'Boks', 'Ring Salonu', 'Can', 60),
        (3, TIME '17:00', 'Boks', 'Ring Salonu', 'Ece', 60),
        (3, TIME '19:00', 'Jiu Jitsu', 'Tatami Salonu', 'Deniz', 90),
        (4, TIME '18:00', 'MMA', 'Kafes Salonu', 'Ada', 60),
        (4, TIME '19:30', 'Boks', 'Ring Salonu', 'Can', 60),
        (5, TIME '17:00', 'Jiu Jitsu', 'Tatami Salonu', 'Deniz', 60),
        (5, TIME '18:30', 'Boks', 'Ring Salonu', 'Ece', 90),
        (6, TIME '11:00', 'MMA', 'Kafes Salonu', 'Ada', 90),
        (6, TIME '13:00', 'Boks', 'Ring Salonu', 'Can', 60)
    ) AS plan(weekday, start_time, lesson, room, trainer, minutes) ON plan.weekday = extract(isodow FROM day)
    JOIN studio.lesson_types l ON l.name = plan.lesson
    JOIN studio.rooms r ON r.name = plan.room
    JOIN studio.trainers t ON t.name = plan.trainer
    ORDER BY day, plan.start_time
    ON CONFLICT DO NOTHING;

-- 5) Bugün ve sonrasında kaydı olmayan derslere üye. Kişi sayısı derse göre değişir; Ring Salonu bazen dolup bekleme listesi açar.
INSERT INTO studio.session_registrations (session_id, member_id)
    SELECT ranked.session_id, ranked.member_id
    FROM (
        SELECT s.id AS session_id, m.id AS member_id, r.capacity,
            row_number() OVER (PARTITION BY s.id ORDER BY md5(s.id || '-' || m.id)) AS place
        FROM studio.sessions s JOIN studio.rooms r ON r.id = s.room_id CROSS JOIN studio.members m
        WHERE s.session_date >= (CURRENT_TIMESTAMP AT TIME ZONE 'Europe/Istanbul')::date
          AND NOT EXISTS (SELECT 1 FROM studio.session_registrations x WHERE x.session_id = s.id)
    ) AS ranked
    WHERE ranked.place <= CASE WHEN ranked.capacity <= 3 THEN 2 + ranked.session_id % 3
        ELSE ranked.capacity / 3 + ranked.session_id % (ranked.capacity / 2) END
    ORDER BY ranked.session_id, ranked.place;

-- 6) Aidatlar: geçen ay ödenmiş, bu ay çoğu ödenmiş, gelecek ay bekliyor. Var olan aidat değişmez.
WITH today AS (
    SELECT (CURRENT_TIMESTAMP AT TIME ZONE 'Europe/Istanbul')::date AS today_date
), months AS (
    SELECT today_date, shift, (date_trunc('month', today_date::timestamp) + shift * interval '1 month')::date AS month_start
    FROM today CROSS JOIN generate_series(-1, 1) AS shift
), dues AS (
    SELECT m.id, m.monthly_fee, months.*, shift = -1 OR (shift = 0 AND m.id % 4 <> 0) AS paid
    FROM studio.members m CROSS JOIN months
    WHERE m.joined_on < month_start + interval '1 month'
)
INSERT INTO studio.membership_dues (member_id, period, amount, is_paid, paid_on)
    SELECT id, to_char(month_start, 'YYYY-MM'), monthly_fee, paid,
        CASE WHEN paid THEN least(greatest(month_start + id, month_start), today_date) END
    FROM dues
    ON CONFLICT DO NOTHING;
COMMIT;
