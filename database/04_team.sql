-- ProjectTracker. Выполните весь файл в Query Tool нужной базы PostgreSQL.
-- Существующие записи сохраняются. Повторный запуск пропускает созданные проекты.
DO $team$
DECLARE
    team_ids integer[];
    pid integer;
    job_id integer;
    root_id integer;
    proj record;
    job record;
    today date := (now() AT TIME ZONE 'UTC')::date;
BEGIN
    PERFORM pg_advisory_xact_lock(72610423);
    INSERT INTO public.users(name,email,role) VALUES
        ('Александр Газдик','gazdik@team.test','Admin'),
        ('Анна Соколова','sokolova@team.test','User'),
        ('Илья Воронин','voronin@team.test','User'),
        ('Мария Волкова','volkova@team.test','User'),
        ('Дмитрий Орлов','orlov@team.test','User'),
        ('Екатерина Белова','belova@team.test','User'),
        ('Максим Лебедев','lebedev@team.test','User')
    ON CONFLICT (lower(email)) DO NOTHING;

    SELECT array_agg(u.user_id ORDER BY x.n) INTO team_ids
    FROM unnest(ARRAY['gazdik','sokolova','voronin','volkova','orlov','belova','lebedev'])
         WITH ORDINALITY AS x(login,n)
    JOIN public.users u ON lower(u.email)=x.login || '@team.test';

    FOR proj IN SELECT * FROM (VALUES
        (1,'Портал сотрудника','Отпуска, справки и согласование заявлений в личном кабинете.',1,ARRAY[1,2,3,4,6]),
        (2,'Мониторинг котельных','Сбор показаний датчиков и оповещения дежурной смены.',5,ARRAY[1,3,5,7]),
        (3,'Учёт оборудования','Инвентаризация рабочих мест и маркировка техники QR-кодами.',7,ARRAY[2,4,5,7]),
        (4,'База знаний ИТ','Инструкции для сотрудников и поиск по частым вопросам.',6,ARRAY[1,2,4,6]),
        (5,'Бронирование переговорных','Календарь занятости залов и заявки на видеоконференции.',2,ARRAY[1,2,3,4,5,6,7])
    ) AS p(n,title,info,lead_idx,people)
    LOOP
        IF EXISTS (SELECT FROM public.projects WHERE name=proj.title AND owner_id=team_ids[proj.lead_idx]) THEN
            CONTINUE;
        END IF;
        INSERT INTO public.projects(name,description,owner_id,created_date)
        VALUES(proj.title,proj.info,team_ids[proj.lead_idx],today-35)
        RETURNING project_id INTO pid;
        INSERT INTO public.users_projects(user_id,project_id)
        SELECT team_ids[i],pid FROM unnest(proj.people) AS m(i);

        -- Номер, название, описание, исполнитель, статус, вес и срок относительно дня загрузки.
        -- В каждом проекте задачи 2 и 3 входят в задачу 1.
        FOR job IN SELECT * FROM (VALUES
        (1,1,'Запустить оформление отпуска','Проверить весь путь от заявления до ответа кадровика.',1,'InProgress',20,5),
        (1,2,'Сверстать форму заявления','Добавить выбор дат и расчёт длительности отпуска.',2,'Completed',15,-15),
        (1,3,'Подключить согласование','Передать заявление руководителю и показать результат сотруднику.',3,'InProgress',25,-2),
        (1,4,'Собрать требования кадровиков','Согласовать перечень справок и сроки выдачи.',6,'Completed',10,-19),
        (1,5,'Проверить пересечения дат','Проверить повторные заявления и совпадения с праздниками.',4,'Planned',20,8),
        (1,6,'Записать видеоинструкцию','Показать перенос отпуска и прикрепление документов.',6,'Planned',10,11),
        (2,1,'Подключить телеметрию','Вывести показания пилотной котельной на экран диспетчера.',5,'InProgress',20,7),
        (2,2,'Составить перечень датчиков','Сверить обозначения и единицы измерения.',7,'Completed',10,-20),
        (2,3,'Настроить сбор показаний','Проверить поступление температуры и давления каждую минуту.',3,'Completed',25,-9),
        (2,4,'Построить суточный график','Сопоставить температуру подачи и обратной линии.',1,'Completed',20,-4),
        (2,5,'Проверить оповещения','Смоделировать потерю сигнала на учебном стенде.',7,'InProgress',15,-1),
        (2,6,'Подготовить памятку диспетчеру','Описать действия при пропуске показаний.',5,'Planned',10,10),
        (3,1,'Завершить инвентаризацию','Сверить итоговое количество устройств с реестром.',7,'Completed',20,-4),
        (3,2,'Проверить серийные номера','Найти дубликаты в выгрузке с рабочих мест.',4,'Completed',15,-18),
        (3,3,'Наклеить QR-коды','Проверить считывание меток на мониторах и системных блоках.',5,'Completed',20,-11),
        (3,4,'Разработать карточку устройства','Показать кабинет, модель и ответственное лицо.',2,'Completed',20,-15),
        (3,5,'Импортировать реестр','Перенести проверенные записи из таблицы.',7,'Completed',15,-9),
        (3,6,'Передать отчёт в бухгалтерию','Выгрузить список техники по подразделениям.',4,'Completed',10,-2),
        (4,1,'Опубликовать раздел по 1С','Объединить инструкции по кадровым заявкам.',6,'InProgress',25,6),
        (4,2,'Описать подписание приказа','Добавить скриншоты личного кабинета.',4,'Completed',15,-6),
        (4,3,'Подготовить статью о переносе отпуска','Показать выбор новых дат и указание причины.',6,'InProgress',15,3),
        (4,4,'Настроить поиск по тегам','Добавить поиск по названию программы и типу заявки.',1,'InProgress',20,4),
        (4,5,'Проверить мобильную версию','Проверить читаемость снимков экрана на телефоне.',2,'Planned',15,-3),
        (4,6,'Собрать отзывы','Разослать форму оценки первым читателям.',4,'Planned',10,12),
        (5,1,'Подготовить прототип календаря','Показать свободные интервалы по всем залам.',2,'Planned',25,14),
        (5,2,'Составить список залов','Уточнить вместимость и оснащение для ВКС.',7,'Planned',10,3),
        (5,3,'Нарисовать сетку недели','Показать пересечения встреч и свободные окна.',2,'Planned',15,7),
        (5,4,'Описать правила бронирования','Согласовать время подготовки зала между встречами.',6,'Planned',10,5),
        (5,5,'Реализовать проверку занятости','Запретить два бронирования зала на одно время.',3,'Planned',25,18),
        (5,6,'Провести пробную встречу','Проверить приглашения, отмену и повторное бронирование.',4,'Planned',15,21)
        ) AS j(p,n,title,info,person,state,points,due) WHERE p=proj.n ORDER BY n
        LOOP
            INSERT INTO public.task(name,description,project_id,owner_id,executor_id,status,weight,
                                    parent_id,created_date,deadline_date,completed_date)
            VALUES(job.title,job.info,pid,team_ids[proj.lead_idx],team_ids[job.person],job.state,job.points,
                   CASE WHEN job.n IN (2,3) THEN root_id END,today-30,today+job.due,
                   CASE WHEN job.state='Completed' THEN today+job.due-1 END)
            RETURNING task_id INTO STRICT job_id;
            IF job.n=1 THEN root_id:=job_id; END IF;
        END LOOP;
        UPDATE public.projects SET percent_complete=s.progress,completed_date=s.finished
        FROM (SELECT round(100.0*sum(CASE WHEN status='Completed' THEN weight ELSE 0 END)/sum(weight),2) progress,
                     CASE WHEN bool_and(status='Completed') THEN max(completed_date) END finished
              FROM public.task WHERE project_id=pid) s WHERE project_id=pid;
    END LOOP;
END $team$;

SELECT p.name, p.percent_complete, count(*) AS tasks,
       count(*) FILTER(WHERE t.status='Completed') AS completed,
       count(*) FILTER(WHERE t.status='InProgress') AS in_progress,
       count(*) FILTER(WHERE t.status='Planned') AS planned
FROM public.projects p JOIN public.task t USING(project_id)
JOIN public.users u ON u.user_id=p.owner_id WHERE u.email LIKE '%@team.test'
GROUP BY p.project_id ORDER BY p.project_id;
