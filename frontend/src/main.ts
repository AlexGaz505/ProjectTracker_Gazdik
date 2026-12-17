import { Component, inject } from "@angular/core";
import { bootstrapApplication } from "@angular/platform-browser";
import { provideHttpClient } from "@angular/common/http";
import {
  provideRouter,
  Router,
  RouterOutlet,
  CanActivateFn,
} from "@angular/router";
import { FormsModule } from "@angular/forms";
import { Api } from "./api";
import { Workspace } from "./workspace";

@Component({
  selector: "tracker-root",
  imports: [RouterOutlet],
  template: "<router-outlet/>",
})
class Root {}
@Component({
  imports: [FormsModule],
  template: `
    <main class="login">
      <form #f="ngForm" (ngSubmit)="login()">
        <small>PROJECTTRACKER</small>
        <h1>Вход в систему</h1>
        <label>
          Электронная почта
          <input
            type="email"
            name="email"
            required
            email
            [(ngModel)]="email"
            autocomplete="username"
            #mail="ngModel"
          />
        </label>
        @if (mail.invalid && mail.touched) {
          <p class="error">Укажите корректную почту</p>
        }
        @if (operator) {
          <label>
            Пароль
            <input
              type="password"
              name="password"
              required
              minlength="8"
              [(ngModel)]="password"
              autocomplete="current-password"
              #pass="ngModel"
            />
          </label>
          @if (pass.invalid && pass.touched) {
            <p class="error">Минимум 8 символов</p>
          }
        } @else {
          <p>Для учебного входа достаточно почты из списка пользователей.</p>
        }
        @if (error) {
          <p class="error" role="alert">{{ error }}</p>
        }
        <button class="primary" [disabled]="!f.valid || busy">Войти</button>
      </form>
    </main>
  `,
})
class Login {
  api = inject(Api);
  router = inject(Router);
  email = "admin@tracker.test";
  get operator() {
    return this.email.trim().toLowerCase() === "admin@tracker.test";
  }
  password = "";
  error = "";
  busy = false;
  async login() {
    this.busy = true;
    try {
      await this.api.send("auth/login", "POST", {
        email: this.email.trim(),
        password: this.operator ? this.password : "",
      });
      await this.router.navigateByUrl("/projects");
    } catch (e: any) {
      this.error = e.message;
    } finally {
      this.busy = false;
    }
  }
}
const signedIn: CanActivateFn = async (route) => {
  const router = inject(Router);
  try {
    const api = inject(Api);
    api.me = await api.send("auth/me");
    if (route.url[0]?.path === "users" && api.me.role !== "Admin")
      return router.parseUrl("/projects");
    return true;
  } catch {
    return router.parseUrl("/login");
  }
};
bootstrapApplication(Root, {
  providers: [
    provideHttpClient(),
    provideRouter([
      { path: "login", component: Login },
      ...["projects/:id", "projects", "tasks", "users", "reports"].map(
        (path) => ({ path, component: Workspace, canActivate: [signedIn] }),
      ),
      { path: "**", redirectTo: "projects" },
    ]),
  ],
});
