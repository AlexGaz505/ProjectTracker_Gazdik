import { Component, inject } from "@angular/core";
import {
  Router,
  ActivatedRoute,
  RouterLink,
  RouterLinkActive,
} from "@angular/router";
import { FormsModule } from "@angular/forms";
import { Api } from "./api";
type Row = Record<string, any>;
const columns: Record<string, string[]> = {
  projects: [
    "name",
    "ownerId",
    "percentComplete",
    "createdDate",
    "completedDate",
  ],
  tasks: [
    "name",
    "projectId",
    "status",
    "executorId",
    "deadlineDate",
    "weight",
    "parentId",
  ],
  users: ["name", "email", "role"],
};
const labels: Record<string, string> = {
  name: "Название",
  email: "Почта",
  role: "Роль",
  projectId: "Проект",
  ownerId: "Владелец",
  percentComplete: "Прогресс",
  createdDate: "Создан",
  completedDate: "Завершён",
  status: "Статус",
  executorId: "Исполнитель",
  deadlineDate: "Срок",
  weight: "Вес",
  parentId: "Родитель",
  projectName: "Проект",
  ownerName: "Владелец",
  memberCount: "Участники",
  taskCount: "Задачи",
  completedTaskCount: "Готово",
  totalWeight: "Общий вес",
  taskName: "Задача",
  executorName: "Исполнитель",
  parentName: "Родитель",
  userName: "Участник",
  isOwner: "Владелец",
  assignedTaskCount: "Назначено",
  openTaskCount: "Открыто",
  daysOverdue: "Дней просрочки",
  childName: "Подзадача",
  childStatus: "Статус",
};
@Component({
  imports: [FormsModule, RouterLink, RouterLinkActive],
  templateUrl: "./workspace.html",
})
export class Workspace {
  api = inject(Api);
  route = inject(ActivatedRoute);
  router = inject(Router);
  me = this.api.me;
  admin = this.me.role === "Admin";
  nav = this.admin
    ? ["projects", "tasks", "users", "reports"]
    : ["projects", "tasks", "reports"];
  manages(p?: Row) {
    return this.admin || p?.ownerId === this.me.id;
  }
  get editableProjects() {
    return this.projects.filter((p) => this.manages(p));
  }
  canEdit(r: Row) {
    return (
      this.admin ||
      (this.kind === "projects"
        ? this.manages(r)
        : this.kind === "tasks" &&
          this.manages(this.projects.find((p) => p.id === r.projectId)))
    );
  }
  get canAdd() {
    return (
      this.admin ||
      this.kind === "projects" ||
      (this.kind === "tasks" &&
        (this.id
          ? this.manages(this.project)
          : this.editableProjects.length > 0))
    );
  }

  titles: Row = {
    projects: "Проекты",
    tasks: "Задачи",
    users: "Пользователи",
    reports: "Отчёты",
  };
  add: Row = {
    projects: "Создать проект",
    tasks: "Создать задачу",
    users: "Добавить пользователя",
  };
  states: Row = {
    Planned: "В плане",
    InProgress: "В работе",
    Completed: "Завершена",
  };
  reports: Row = {
    "projects-summary": "Сводка проектов",
    "tasks-details": "Детали задач",
    "project-members": "Участники проектов",
    "overdue-tasks": "Просроченные задачи",
    "task-hierarchy": "Иерархия задач",
  };
  keys = Object.keys;
  section = this.route.snapshot.url[0].path;
  id = Number(this.route.snapshot.paramMap.get("id"));
  kind = this.id ? "tasks" : this.section;
  report = "projects-summary";
  asOf = "";
  filterProject = 0;
  person = 0;
  status = "";
  query = "";
  overdue = false;
  users: Row[] = [];
  projects: Row[] = [];
  tasks: Row[] = [];
  members: Row[] = [];
  team: Row[] = [];
  rows: Row[] = [];
  project?: Row;
  memberId = 0;
  sortKey = "";
  direction = 1;
  cards = false;
  edit: Row | null = null;
  error = "";
  busy = false;
  loading = true;
  ngOnInit() {
    this.run(() => this.load());
  }
  async run(fn: () => Promise<void>) {
    if (this.busy) return;
    this.busy = true;
    this.error = "";
    try {
      await fn();
    } catch (e: any) {
      this.error = e.message;
    } finally {
      this.busy = false;
      this.loading = false;
    }
  }
  async load() {
    [this.users, this.projects, this.tasks] = await Promise.all(
      ["users", "projects", "tasks"].map((x) => this.api.send<Row[]>(x)),
    );
    if (this.id) {
      this.project = await this.api.send("projects/" + this.id);
      this.members = await this.api.send("projects/" + this.id + "/members");
      this.memberId = 0;
    }
    await this.search();
  }
  async search() {
    let url = this.kind;
    const q = new URLSearchParams();
    if (this.kind === "reports") {
      url += "/" + this.report;
      if (this.report === "overdue-tasks") {
        if (this.asOf) q.set("asOf", this.asOf);
      } else if (this.report !== "projects-summary" && this.filterProject)
        q.set("projectId", String(this.filterProject));
    } else {
      if (this.query.trim()) q.set("search", this.query.trim());
      if (this.person)
        q.set(
          this.kind === "tasks" ? "executorId" : "memberId",
          String(this.person),
        );
      if (this.kind === "tasks") {
        if (this.id || this.filterProject)
          q.set("projectId", String(this.id || this.filterProject));
        if (this.status) q.set("status", this.status);
        if (this.overdue) q.set("overdue", "true");
      }
    }
    this.rows = await this.api.send(url + "?" + q);
    this.order();
  }
  apply() {
    this.run(() => this.search());
  }
  reset() {
    this.query = this.status = this.asOf = "";
    this.person = this.filterProject = 0;
    this.overdue = false;
    this.apply();
  }
  get cols() {
    return (
      columns[this.kind] ||
      Object.keys(this.rows[0] || {}).filter((k) => !k.endsWith("Id"))
    );
  }
  label(k: string) {
    return k === "name" && this.kind === "users" ? "Имя" : labels[k] || k;
  }
  name(list: Row[], id: number) {
    return list.find((x) => x.id === id)?.name || "—";
  }
  value(r: Row, k: string): string {
    const v = r[k];
    if (v == null) return "—";
    if (k === "ownerId" || k === "executorId") return this.name(this.users, v);
    if (k === "projectId") return this.name(this.projects, v);
    if (k === "parentId") return this.name(this.tasks, v);
    if (k === "status" || k === "childStatus") return this.states[v];
    if (k === "role") return "Пользователь";

    if (k === "percentComplete") return v + "%";
    if (k.endsWith("Date")) return v.split("-").reverse().join(".");
    if (typeof v === "boolean") return v ? "Да" : "Нет";
    return String(v);
  }
  sort(k: string) {
    this.direction = this.sortKey === k ? -this.direction : 1;
    this.sortKey = k;
    this.order();
  }
  order() {
    const k = this.sortKey;
    if (k)
      this.rows.sort((a, b) => {
        const val = (r: Row) =>
          k.endsWith("Date") ? r[k] || "" : this.value(r, k);
        return (
          this.direction *
          (typeof a[k] === "number" && !k.endsWith("Id")
            ? a[k] - b[k]
            : val(a).localeCompare(val(b), "ru", { numeric: true }))
        );
      });
  }
  get candidates() {
    return this.users.filter((u) => !this.members.some((m) => m.id === u.id));
  }
  get parents() {
    return this.tasks.filter(
      (t) =>
        t.projectId === this.edit?.projectId &&
        t.id !== this.edit?.id &&
        (t.status !== "Completed" || t.id === this.edit?.parentId),
    );
  }
  open(row?: Row) {
    this.run(async () => {
      const data = row
        ? await this.api.send(this.kind + "/" + row.id)
        : {
            name: "",
            role: "User",
            description: "",
            weight: 1,
            projectId:
              this.id ||
              this.editableProjects.find((p) => p.id === this.filterProject)
                ?.id ||
              null,
            ownerId:
              this.kind === "projects" && !this.admin ? this.me.id : null,
            executorId: null,
            parentId: null,
          };
      if (this.kind === "tasks") await this.teamFor(data);
      this.edit = data;
    });
  }
  async teamFor(data: Row) {
    this.team = data.projectId
      ? await this.api.send("projects/" + data.projectId + "/members")
      : [];
    if (!data.ownerId)
      data.ownerId =
        this.projects.find((p) => p.id === data.projectId)?.ownerId || null;
  }
  changeProject() {
    const d = this.edit!;
    d.ownerId = d.executorId = d.parentId = null;
    this.team = [];
    this.run(() => this.teamFor(d));
  }
  save() {
    const d = this.edit!;
    const fields: Row = {
      users: ["name", "email", "role"],
      projects: ["name", "description", "ownerId"],
      tasks: [
        "name",
        "description",
        "weight",
        "projectId",
        "ownerId",
        "executorId",
        "parentId",
        "deadlineDate",
      ],
    };
    const body = Object.fromEntries(
      fields[this.kind].map((k: string) => [
        k,
        typeof d[k] === "string" ? d[k].trim() : d[k],
      ]),
    );
    this.mutate(
      this.kind + (d.id ? "/" + d.id : ""),
      d.id ? "PUT" : "POST",
      body,
    );
  }
  mutate(path: string, method: string, body?: Row) {
    this.run(async () => {
      await this.api.send(path, method, body);
      this.edit = null;
      await this.load();
    });
  }
  remove(r: Row) {
    if (confirm("Удалить «" + r.name + "»?"))
      this.mutate(this.kind + "/" + r.id, "DELETE");
  }
  transition(r: Row) {
    this.mutate("tasks/" + r.id + "/status", "PATCH", {
      status: r.status === "InProgress" ? "Completed" : "InProgress",
    });
  }
  member(u?: Row) {
    if (!u || confirm("Исключить " + u.name + " из проекта?"))
      this.mutate(
        "projects/" + this.id + "/members/" + (u?.id || this.memberId),
        u ? "DELETE" : "POST",
      );
  }
  logout() {
    this.run(async () => {
      await this.api.send("auth/logout", "POST", { exit: true });
      await this.router.navigateByUrl("/login");
    });
  }
}
