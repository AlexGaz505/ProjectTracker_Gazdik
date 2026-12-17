import { inject, Injectable } from "@angular/core";
import { HttpClient, HttpErrorResponse } from "@angular/common/http";
import { firstValueFrom } from "rxjs";
import { Router } from "@angular/router";

@Injectable({ providedIn: "root" })
export class Api {
  me!: { id: number; role: string; email: string };
  private http = inject(HttpClient);
  private router = inject(Router);
  async send<T = any>(
    path: string,
    method = "GET",
    body?: unknown,
  ): Promise<T> {
    try {
      return await firstValueFrom(
        this.http.request<T>(method, "/api/" + path, { body }),
      );
    } catch (e) {
      if (e instanceof HttpErrorResponse) {
        if (e.status === 401) {
          if (path !== "auth/login") void this.router.navigateByUrl("/login");
          throw Error(
            path === "auth/login"
              ? "Неверная почта или пароль"
              : "Войдите снова",
          );
        }
        if (e.status === 403)
          throw Error("Недостаточно прав для этого действия.");
        throw Error(
          e.error?.detail ||
            e.error?.title ||
            "Нет ответа от API. Проверьте запуск сервера.",
        );
      }
      throw e;
    }
  }
}
