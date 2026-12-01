-- Только чтение. Не меняет исходную базу.
-- Ожидается имя таблицы public.task (как в SQL-приложении курсовой).
-- Результаты помогают подготовить миграцию; это не автоматическая миграция.

-- 1. Фактические таблицы и столбцы.
SELECT table_name, column_name, data_type, is_nullable
FROM information_schema.columns
WHERE table_schema = 'public' AND table_name IN ('users','projects','task','tasks','users_projects')
ORDER BY table_name, ordinal_position;

-- 2. Значения ролей и статусов, которые нужно сопоставить правилам API.
SELECT role, count(*) FROM public.users GROUP BY role;
SELECT status, count(*) FROM public.task GROUP BY status;

-- 3. Неполные профили и дубли email без учёта регистра.
SELECT user_id, name, email, role FROM public.users
WHERE name IS NULL OR btrim(name) = '' OR email IS NULL OR btrim(email) = ''
   OR role IS NULL OR role NOT IN ('User','Admin');
SELECT lower(email) AS normalized_email, count(*) FROM public.users
GROUP BY lower(email) HAVING count(*) > 1;

-- 4. Создатели/исполнители, не участвующие в проекте.
SELECT t.task_id, t.owner_id, t.executor_id, t.project_id FROM public.task t
WHERE t.owner_id IS NULL
   OR NOT EXISTS (SELECT 1 FROM public.users_projects up
                  WHERE up.user_id = t.owner_id AND up.project_id = t.project_id)
   OR (t.executor_id IS NOT NULL AND NOT EXISTS
       (SELECT 1 FROM public.users_projects up
        WHERE up.user_id = t.executor_id AND up.project_id = t.project_id));

-- 5. Владельцы, не включённые в участники своих проектов.
SELECT p.project_id, p.owner_id FROM public.projects p
WHERE NOT EXISTS (SELECT 1 FROM public.users_projects up
                  WHERE up.user_id = p.owner_id AND up.project_id = p.project_id);

-- 6. Неверные статусы, сложность, даты и родители из другого проекта.
SELECT t.task_id, t.status, t.weight, t.parent_id FROM public.task t
LEFT JOIN public.task p ON p.task_id = t.parent_id
WHERE t.status NOT IN ('Planned','InProgress','Completed') OR t.status IS NULL
   OR t.weight IS NULL OR t.weight NOT BETWEEN 1 AND 100
   OR t.deadline_date IS NULL OR t.created_date IS NULL
   OR ((t.status = 'Completed') <> (t.completed_date IS NOT NULL))
   OR (t.completed_date IS NOT NULL AND t.completed_date < t.created_date)
   OR (t.parent_id IS NOT NULL AND (p.task_id IS NULL OR t.project_id <> p.project_id));

-- 7. Циклы в цепочках родителей. Пустой результат означает отсутствие циклов.
WITH RECURSIVE chain AS (
    SELECT task_id AS start_id, task_id, parent_id, ARRAY[task_id] AS path, false AS cycle
    FROM public.task
    UNION ALL
    SELECT c.start_id, p.task_id, p.parent_id, c.path || p.task_id, p.task_id = ANY(c.path)
    FROM chain c JOIN public.task p ON p.task_id = c.parent_id WHERE NOT c.cycle
)
SELECT DISTINCT start_id FROM chain WHERE cycle;

-- 8. Завершённые родители с незавершёнными подзадачами.
SELECT DISTINCT p.task_id FROM public.task p
JOIN public.task c ON c.parent_id = p.task_id
WHERE p.status = 'Completed' AND c.status <> 'Completed';

-- 9. Сравнение сохранённого прогресса с формулой этой версии.
SELECT p.project_id, p.percent_complete AS stored_progress,
    COALESCE(round(100.0 * SUM(CASE WHEN t.status='Completed' THEN t.weight ELSE 0 END)
        / NULLIF(SUM(t.weight),0),2),0) AS calculated_progress
FROM public.projects p LEFT JOIN public.task t ON t.project_id = p.project_id
GROUP BY p.project_id, p.percent_complete ORDER BY p.project_id;

-- 10. Внешние ключи и существующие триггеры для ручного сравнения.
SELECT conrelid::regclass AS table_name, conname, pg_get_constraintdef(oid)
FROM pg_constraint WHERE conrelid IN
    ('public.users'::regclass,'public.projects'::regclass,'public.task'::regclass,'public.users_projects'::regclass)
ORDER BY conrelid, conname;
SELECT event_object_table, trigger_name, action_statement FROM information_schema.triggers
WHERE trigger_schema = 'public' AND event_object_table IN ('users','projects','task','users_projects');
