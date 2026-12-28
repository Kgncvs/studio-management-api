-- Sonradan eklenen özellikler: üye telefonu ve üyelik başlangıcı, yoklama, ders süresi.
-- 03_features.sql sonrasında, yönetici (postgres) rolüyle çalıştırın.
-- Yalnızca yeni sütun ekler, var olan kaydı silmez. Yeniden çalıştırmak güvenlidir (IF NOT EXISTS).
BEGIN;

-- 1) Üye bilgileri. Eski üyelerin gerçek bilgisi bilinmediği için ikisi de boş kalabilir (NULL).
ALTER TABLE studio.members
    ADD COLUMN IF NOT EXISTS phone text CHECK (phone ~ '^(0[0-9]{10}|[+][0-9]{8,15})$'),
    ADD COLUMN IF NOT EXISTS joined_on date;
GRANT UPDATE (phone, joined_on) ON studio.members TO studio_backend;
-- Uydurma örnekler; MockStudioRepository ile aynıdır. Dolu bilgi ve adı değişmiş üye değişmez.
UPDATE studio.members m SET phone = sample.phone, joined_on = sample.joined_on
    FROM (VALUES
        (1, 'Selin Aydın', '05000000001', DATE '2026-09-01'),
        (2, 'Merve Kılıç', '05000000002', DATE '2026-09-02'),
        (3, 'Burak Şahin', '05000000003', DATE '2026-09-03')
    ) AS sample(id, name, phone, joined_on)
    WHERE m.id = sample.id AND m.name = sample.name AND m.phone IS NULL AND m.joined_on IS NULL;

-- 2) Yoklama: true geldi, false gelmedi, NULL yoklama alınmadı. Yalnızca bu sütun güncellenebilir.
ALTER TABLE studio.session_registrations ADD COLUMN IF NOT EXISTS attended boolean;
GRANT UPDATE (attended) ON studio.session_registrations TO studio_backend;

-- 3) Ders süresi (dakika); eğitmen kazancı bundan hesaplanır. Eski dersler bir saat sayılır.
-- studio_backend bu tabloda zaten INSERT ve UPDATE yapabildiği için yeni izin gerekmez.
ALTER TABLE studio.sessions
    ADD COLUMN IF NOT EXISTS duration_minutes integer NOT NULL DEFAULT 60 CHECK (duration_minutes BETWEEN 15 AND 240);

COMMIT;
