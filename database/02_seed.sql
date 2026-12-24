-- İlk ekranda görülebilecek ders, salon, eğitmen ve üye örneklerini ekler.
-- Yalnızca sentetik örnek veri. SQL Editor'da yönetici olarak, 01_schema.sql sonrası çalıştırın.
-- Kurulum sırası: 01_schema.sql, 02_seed.sql, 03_features.sql.
-- Tekrar çalıştırmak mevcut kayıtları güncellemez/silmez ve tarihlerini kaydırmaz.
BEGIN;
INSERT INTO studio.rooms (id, name) VALUES (1, 'Ring Salonu'), (2, 'Tatami Salonu'), (3, 'Kafes Salonu') ON CONFLICT DO NOTHING;
INSERT INTO studio.trainers (id, name, hourly_fee) VALUES
    (1, 'Ece', 600), (2, 'Deniz', 550), (3, 'Ada', 650), (4, 'Can', 500) ON CONFLICT DO NOTHING;
INSERT INTO studio.lesson_types (id, name) VALUES (1, 'Boks'), (2, 'Jiu Jitsu'), (3, 'MMA') ON CONFLICT DO NOTHING;
INSERT INTO studio.members (id, name, monthly_fee) VALUES
    (1, 'Selin Aydın', 1800), (2, 'Merve Kılıç', 1800), (3, 'Burak Şahin', 1800), (4, 'Elif Yıldız', 1800),
    (5, 'Gökhan Öztürk', 1800), (6, 'Zeynep Çelik', 1800), (7, 'İrem Doğan', 1800), (8, 'Emre Koç', 1800),
    (9, 'Ayşe Güneş', 1800), (10, 'Derya Arslan', 1800), (11, 'Onur Kaplan', 1800), (12, 'Çiğdem Polat', 1800) ON CONFLICT DO NOTHING;
INSERT INTO studio.enrollments (member_id, lesson_type_id)
    SELECT m.id, l.id FROM studio.members m JOIN studio.lesson_types l ON l.id = (m.id - 1) % 3 + 1
    WHERE m.id <= 12 ON CONFLICT DO NOTHING;
-- JOIN: tekrar çalıştırmada salon, eğitmen veya ders türü silinmişse o örnek oturum atlanır.
INSERT INTO studio.sessions (id, session_date, start_time, lesson_type_id, room_id, trainer_id)
    SELECT sample.id, (CURRENT_TIMESTAMP AT TIME ZONE 'Europe/Istanbul')::date + sample.day_offset,
        sample.start_time, l.id, r.id, t.id
    FROM (VALUES
        (1, 0, TIME '17:00', 1, 1, 1),
        (2, 0, TIME '18:00', 2, 2, 2),
        (3, 1, TIME '10:00', 3, 3, 3),
        (4, -1, TIME '16:00', 1, 1, 4)
    ) AS sample(id, day_offset, start_time, lesson_type_id, room_id, trainer_id)
    JOIN studio.lesson_types l ON l.id = sample.lesson_type_id
    JOIN studio.rooms r ON r.id = sample.room_id
    JOIN studio.trainers t ON t.id = sample.trainer_id
    ON CONFLICT DO NOTHING;
-- Yalnızca ilk kurulumda eklenir. 03_features.sql sonrasında ödenmiş kayıt ödeme günü de ister
-- ve örnek aidatları o dosya ekler; bu yüzden tekrar çalıştırmada bu adım atlanır.
INSERT INTO studio.membership_dues (member_id, period, amount, is_paid)
    SELECT sample.member_id, to_char(CURRENT_TIMESTAMP AT TIME ZONE 'Europe/Istanbul', 'YYYY-MM'), 1800, sample.is_paid
    FROM (VALUES (1, true), (2, false)) AS sample(member_id, is_paid)
    WHERE NOT EXISTS (SELECT 1 FROM studio.membership_dues)
      AND to_regclass('studio.session_registrations') IS NULL;

-- Açık kimliklerle seed sonrası yeni kayıtların kimlikleri çakışmaz; tekrar çalıştırma sequence'i geriye almaz.
SELECT setval('studio.rooms_id_seq', greatest((SELECT max(id) FROM studio.rooms), (SELECT last_value FROM studio.rooms_id_seq)));
SELECT setval('studio.trainers_id_seq', greatest((SELECT max(id) FROM studio.trainers), (SELECT last_value FROM studio.trainers_id_seq)));
SELECT setval('studio.lesson_types_id_seq', greatest((SELECT max(id) FROM studio.lesson_types), (SELECT last_value FROM studio.lesson_types_id_seq)));
SELECT setval('studio.sessions_id_seq', greatest((SELECT max(id) FROM studio.sessions), (SELECT last_value FROM studio.sessions_id_seq)));
SELECT setval('studio.members_id_seq', greatest((SELECT max(id) FROM studio.members), (SELECT last_value FROM studio.members_id_seq)));
COMMIT;
