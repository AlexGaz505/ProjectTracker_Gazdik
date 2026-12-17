namespace ProjectTracker.Api.Models;

public class User
{
    public int Id { get; private set; }
    public string Name { get; private set; } = "";
    public string Email { get; private set; } = "";
    public string Role { get; private set; } = "User";
    public List<Project> Projects { get; private set; } = [];


    private User() { }

    public User(string name, string email, string role) => Update(name, email, role);

    public void Update(string name, string email, string role)
    {
        Name = Rules.Text(name, "Имя", 100);
        Email = Rules.Text(email, "Email", 254).ToLowerInvariant();
        if (Email == "admin@tracker.test") throw new DomainException("Адрес зарезервирован для оператора.");
        if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(Email))
            throw new DomainException("Неверный формат email.");
        if (role is not ("User" or "Admin"))
            throw new DomainException("Роль должна быть User или Admin.");
        Role = role;
    }

    public bool CanBeAssignedTo(Project project) => project.Members.Any(user => user.Id == Id);

    public int CountOpenTasks(IEnumerable<TodoItem> tasks) =>
        tasks.Count(task => task.ExecutorId == Id && task.Status != TaskStatuses.Completed);
}
