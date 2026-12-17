namespace ProjectTracker.Api.Models;

public static class TaskStatuses
{
    public const string Planned = "Planned";
    public const string InProgress = "InProgress";
    public const string Completed = "Completed";
}

public class TodoItem
{
    public int Id { get; private set; }
    public string Name { get; private set; } = "";
    public string Description { get; private set; } = "";
    public string Status { get; private set; } = TaskStatuses.Planned;
    public int Weight { get; private set; }
    public int? ParentId { get; private set; }
    public TodoItem? Parent { get; private set; }
    public List<TodoItem> Children { get; private set; } = [];
    public int ProjectId { get; private set; }
    public Project Project { get; private set; } = null!;
    public int OwnerId { get; private set; }
    public User Owner { get; private set; } = null!;
    public int? ExecutorId { get; private set; }
    public User? Executor { get; private set; }
    public DateOnly CreatedDate { get; private set; }
    public DateOnly DeadlineDate { get; private set; }
    public DateOnly? CompletedDate { get; private set; }

    private TodoItem() { }

    public TodoItem(Project project, string name, string description, int weight,
        User owner, User? executor, DateOnly deadline, TodoItem? parent, DateOnly today)
    {
        Project = project;
        ProjectId = project.Id;
        CreatedDate = today;
        Update(name, description, weight, owner, executor, deadline, parent);
    }

    public void Update(string name, string description, int weight, User owner,
        User? executor, DateOnly deadline, TodoItem? parent)
    {
        Name = Rules.Text(name, "Название задачи", 200);
        Description = Rules.Text(description, "Описание задачи", 4000);
        if (weight is < 1 or > 100) throw new DomainException("Сложность должна быть от 1 до 100.");
        if (!owner.CanBeAssignedTo(Project)) throw new DomainException("Создатель задачи должен участвовать в проекте.");
        if (deadline == default) throw new DomainException("Укажите срок задачи.");
        Weight = weight;
        Owner = owner;
        OwnerId = owner.Id;
        DeadlineDate = deadline;
        AssignExecutor(executor);
        SetParent(parent);
    }

    public void AssignExecutor(User? executor)
    {
        if (executor is not null && !executor.CanBeAssignedTo(Project))
            throw new DomainException("Исполнитель должен участвовать в проекте.");
        Executor = executor;
        ExecutorId = executor?.Id;
    }

    private void SetParent(TodoItem? parent)
    {
        if (parent is not null)
        {
            if (ReferenceEquals(parent, this) || (Id != 0 && parent.Id == Id))
                throw new DomainException("Задача не может быть родителем самой себя.");
            if (parent.ProjectId != ProjectId) throw new DomainException("Родитель должен принадлежать тому же проекту.");
            // Проверяем всю цепочку, а не только непосредственного родителя.
            var visited = new HashSet<int>();
            for (var current = parent; current is not null; current = current.Parent)
            {
                if ((Id != 0 && current.Id == Id) || !visited.Add(current.Id))
                    throw new DomainException("Цикл в иерархии задач запрещён.");
            }
            if (parent.Status == TaskStatuses.Completed && ParentId != parent.Id)
                throw new DomainException("Сначала верните родительскую задачу в работу.");
        }
        Parent = parent;
        ParentId = parent?.Id;
    }

    public void Start()
    {
        if (Status != TaskStatuses.Planned) throw new DomainException("Начать можно только запланированную задачу.");
        Status = TaskStatuses.InProgress;
    }

    public void Complete(DateOnly today)
    {
        if (Status != TaskStatuses.InProgress) throw new DomainException("Завершить можно только задачу в работе.");
        if (Project.Tasks.Any(task => task.ParentId == Id && task.Status != TaskStatuses.Completed))
            throw new DomainException("Сначала завершите все подзадачи.");
        Status = TaskStatuses.Completed;
        CompletedDate = today;
    }

    public void Reopen()
    {
        if (Status != TaskStatuses.Completed) throw new DomainException("Вернуть в работу можно только завершённую задачу.");
        var visited = new HashSet<int>();
        for (TodoItem? current = this; current is not null; current = current.Parent)
        {
            if (!visited.Add(current.Id) || current.ProjectId != ProjectId)
                throw new DomainException("Некорректная иерархия задач.");
            if (current.Status != TaskStatuses.Completed) continue;
            current.Status = TaskStatuses.InProgress;
            current.CompletedDate = null;
        }
    }

    public bool IsOverdue(DateOnly today) => Status != TaskStatuses.Completed && DeadlineDate < today;
}
