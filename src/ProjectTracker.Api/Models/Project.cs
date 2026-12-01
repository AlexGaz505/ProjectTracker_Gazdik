namespace ProjectTracker.Api.Models;

public class Project
{
    public int Id { get; private set; }
    public string Name { get; private set; } = "";
    public string? Description { get; private set; }
    public int OwnerId { get; private set; }
    public User Owner { get; private set; } = null!;
    public DateOnly CreatedDate { get; private set; }
    public decimal PercentComplete { get; private set; }
    public DateOnly? CompletedDate { get; private set; }
    public List<User> Members { get; private set; } = [];
    public List<TodoItem> Tasks { get; private set; } = [];

    private Project() { }

    public Project(string name, string? description, User owner, DateOnly today)
    {
        CreatedDate = today;
        Update(name, description, owner);
    }

    public void Update(string name, string? description, User owner)
    {
        Name = Rules.Text(name, "Название проекта", 200);
        if (description?.Length > 4000) throw new DomainException("Описание: максимум 4000 символов.");
        Description = description?.Trim();
        Owner = owner;
        OwnerId = owner.Id;
        AddMember(owner);
    }

    public void AddMember(User user)
    {
        if (!Members.Any(member => member.Id == user.Id)) Members.Add(user);
    }

    public void RemoveMember(User user)
    {
        if (user.Id == OwnerId) throw new DomainException("Нельзя исключить владельца проекта.");
        if (Tasks.Any(task => task.OwnerId == user.Id || task.ExecutorId == user.Id))
            throw new DomainException("Сначала измените создателя и исполнителя связанных задач.");
        Members.Remove(user);
    }

    public decimal CalculateProgress()
    {
        var totalWeight = Tasks.Sum(task => (long)task.Weight);
        if (totalWeight == 0) return 0;
        var completedWeight = Tasks.Where(task => task.Status == TaskStatuses.Completed)
            .Sum(task => (long)task.Weight);
        return Math.Round(100m * completedWeight / totalWeight, 2);
    }

    // Вызывается после добавления, изменения или удаления задачи в одной транзакции.
    public void RefreshProgress(DateOnly today)
    {
        PercentComplete = CalculateProgress();
        var allCompleted = Tasks.Count > 0 && Tasks.All(task => task.Status == TaskStatuses.Completed);
        CompletedDate = allCompleted ? CompletedDate ?? today : null;
    }
}
