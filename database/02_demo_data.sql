-- Необязательно. Выполнить один раз после 01_schema.sql в пустой базе.
BEGIN;
DO $$ BEGIN
    IF EXISTS (SELECT 1 FROM public.users) OR EXISTS (SELECT 1 FROM public.projects)
       OR EXISTS (SELECT 1 FROM public.task) THEN
        RAISE EXCEPTION 'Демонстрационные данные добавляются только в пустую базу';
    END IF;
END $$;

INSERT INTO public.users(user_id, name, email, role) VALUES
    (1, 'Алексей Газдик', 'alex@example.test', 'Admin'),
    (2, 'Илья', 'ilya@example.test', 'User'),
    (3, 'Мария', 'maria@example.test', 'User');

INSERT INTO public.projects(project_id, name, description, owner_id, created_date, percent_complete) VALUES
    (1, 'Учебный Web API', 'Проект с участниками, задачами и подзадачами.', 1, CURRENT_DATE - 7, 16.67),
    (2, 'Следующий учебный проект', 'Пока без задач.', 2, CURRENT_DATE, 0);

INSERT INTO public.users_projects(user_id, project_id) VALUES (1,1), (2,1), (3,1), (2,2);

INSERT INTO public.task(task_id, name, description, status, weight, parent_id,
    project_id, owner_id, executor_id, created_date, deadline_date, completed_date) VALUES
    (1, 'Подготовить сервер', 'Объединить результаты и проверить серверную часть.',
     'InProgress', 2, NULL, 1, 1, 1, CURRENT_DATE - 7, CURRENT_DATE + 3, NULL),
    (2, 'Спроектировать модели', 'Создать три класса с бизнес-методами.',
     'Completed', 1, 1, 1, 1, 2, CURRENT_DATE - 6, CURRENT_DATE - 2, CURRENT_DATE - 1),
    (3, 'Реализовать контроллеры', 'Добавить CRUD и запросы с объединением данных.',
     'Planned', 3, 1, 1, 1, 2, CURRENT_DATE - 5, CURRENT_DATE - 1, NULL);

SELECT setval(pg_get_serial_sequence('public.users','user_id'), (SELECT max(user_id) FROM public.users));
SELECT setval(pg_get_serial_sequence('public.projects','project_id'), (SELECT max(project_id) FROM public.projects));
SELECT setval(pg_get_serial_sequence('public.task','task_id'), (SELECT max(task_id) FROM public.task));
COMMIT;
