"""HTTP-проверка реального API. Python 3, без сторонних библиотек.

Запуск: python tests/smoke_api.py http://localhost:5153
Проверка создаёт свои записи с уникальным префиксом и удаляет их после успеха.
При ошибке оставляет записи для диагностики. Используйте учебную/тестовую БД.
"""
import datetime as dt
import json
import sys
import uuid
from urllib.error import HTTPError
from urllib.parse import urlencode
from urllib.request import Request, build_opener, HTTPCookieProcessor
import os
import getpass
urlopen = build_opener(HTTPCookieProcessor()).open

BASE = (sys.argv[1] if len(sys.argv) > 1 else 'http://localhost:5153').rstrip('/')
PREFIX = 'smoke-' + uuid.uuid4().hex[:10]
checks = 0


def check(condition, message):
    global checks
    assert condition, message
    checks += 1


def request(method, path, body=None, expected=200):
    payload = None if body is None else json.dumps(body).encode()
    req = Request(BASE + path, data=payload, method=method,
                  headers={'Content-Type': 'application/json'})
    try:
        response = urlopen(req, timeout=20)
    except HTTPError as error:
        response = error
    raw = response.read().decode()
    check(response.status == expected,
          f'{method} {path}: expected {expected}, got {response.status}: {raw}')
    return json.loads(raw) if raw else None


def user(number):
    return request('POST', '/api/users', {
        'name': f'{PREFIX} user {number}', 'email': f'{PREFIX}-{number}@example.test', 'role': 'User'
    }, 201)


def project(name, owner):
    return request('POST', '/api/projects', {
        'name': f'{PREFIX} {name}', 'description': 'HTTP integration test', 'ownerId': owner['id']
    }, 201)


def task_body(name, project_id, owner_id, executor_id=None, parent_id=None, weight=1):
    return {
        'name': f'{PREFIX} {name}', 'description': 'Проверка бизнес-правил через HTTP',
        'weight': weight, 'projectId': project_id, 'ownerId': owner_id,
        'executorId': executor_id, 'parentId': parent_id,
        'deadlineDate': (dt.datetime.now(dt.timezone.utc).date() - dt.timedelta(days=2)).isoformat()
    }


def status(task, value, expected=200):
    return request('PATCH', f'/api/tasks/{task["id"]}/status', {'status': value}, expected)


def progress(project_id):
    return request('GET', f'/api/projects/{project_id}')


def main():
    request('GET', '/api/users', expected=401)
    password = os.getenv('TRACKER_PASSWORD') or getpass.getpass('Пароль сайта: ')
    request('POST', '/api/auth/login', {'email':'admin@tracker.test','password':password})
    request('GET', '/')
    spec = request('GET', '/openapi/v1.json')
    check('/api/reports/task-hierarchy' in spec['paths'], 'OpenAPI must describe reports')
    u1, u2, u3, outsider = [user(n) for n in range(4)]
    request('POST', '/api/users', {'name': 'Duplicate', 'email': u1['email'].upper(), 'role': 'User'}, 409)
    request('POST', '/api/users', {'name': 'Invalid', 'email': 'not-email', 'role': 'User'}, 400)
    request('POST', '/api/users', {'name': 'Invalid', 'email': 'a@example.test', 'role': 'Manager'}, 400)
    request('POST', '/api/users', {'name': '   ', 'email': 'a@example.test', 'role': 'User'}, 400)
    request('PUT', f'/api/users/{u3["id"]}', {
        'name': u3['name'] + ' edited', 'email': u3['email'], 'role': 'User'
    })
    check(len(request('GET', '/api/users?' + urlencode({'search': PREFIX}))) == 4, 'User search')
    request('GET', '/api/users/2147483647', expected=404)

    p1, p2 = project('primary', u1), project('secondary', u2)
    pid = p1['id']
    check(progress(pid)['percentComplete'] == 0, 'Empty project progress')
    members = request('GET', f'/api/projects/{pid}/members')
    check([u['id'] for u in members] == [u1['id']], 'Owner must automatically become a member')
    request('POST', f'/api/projects/{pid}/members/{u2["id"]}', expected=204)
    request('POST', f'/api/projects/{pid}/members/{u2["id"]}', expected=204)
    request('POST', f'/api/projects/{pid}/members/{u3["id"]}', expected=204)
    check(len(request('GET', f'/api/projects/{pid}/members')) == 3, 'Membership must be unique')
    request('DELETE', f'/api/projects/{pid}/members/{u1["id"]}', expected=400)
    request('PUT', f'/api/projects/{pid}', {
        'name': p1['name'] + ' edited', 'description': 'Updated', 'ownerId': u1['id']
    })
    filtered_projects = request('GET', '/api/projects?' + urlencode({'search': PREFIX, 'memberId': u1['id']}))
    check([p['id'] for p in filtered_projects] == [pid], 'Project member filter')

    root_input = task_body('root', pid, u1['id'], u1['id'], weight=2)
    root = request('POST', '/api/tasks', root_input, 201)
    child_input = task_body('child', pid, u1['id'], u2['id'], root['id'], 1)
    child = request('POST', '/api/tasks', child_input, 201)
    other_input = task_body('other child', pid, u1['id'], None, root['id'], 3)
    other = request('POST', '/api/tasks', other_input, 201)
    request('POST', '/api/tasks', task_body('bad executor', pid, u1['id'], outsider['id']), 400)
    request('POST', '/api/tasks', task_body('bad creator', pid, outsider['id']), 400)
    request('POST', '/api/tasks', task_body('bad weight', pid, u1['id'], weight=0), 400)
    request('POST', '/api/tasks', {**root_input, 'executorId': 2147483647}, 404)
    request('POST', '/api/tasks', {**root_input, 'deadlineDate': 'wrong'}, 400)
    request('GET', '/api/tasks?status=Unknown', expected=400)
    status(root, 'Completed', 400)
    status(root, 'InProgress')
    status(root, 'Completed', 400)
    status(child, 'InProgress')
    status(child, 'Completed')
    check(progress(pid)['percentComplete'] == 16.67, 'Weighted progress 1/6')
    status(other, 'InProgress')
    status(other, 'Completed')
    check(progress(pid)['percentComplete'] == 66.67, 'Weighted progress 4/6')
    status(root, 'Completed')
    done = progress(pid)
    check(done['percentComplete'] == 100 and done['completedDate'] is not None, 'Completed project date')
    status(root, 'Completed')  # Повтор того же состояния безопасен.
    request('POST', '/api/tasks', task_body('new child', pid, u1['id'], parent_id=root['id']), 400)
    request('POST', '/api/auth/login', {'email':'admin@tracker.test','password':''},401)
    request('POST', '/api/auth/login', {'email':outsider['email'],'password':''})
    check(request('GET','/api/projects') == [], 'Private projects')
    request('GET', f'/api/tasks/{root["id"]}',expected=404)
    for report in ['tasks-details','projects-summary','project-members','overdue-tasks','task-hierarchy']:
        check(request('GET','/api/reports/'+report)==[], 'Filtered '+report)
    request('POST', '/api/auth/login', {'email':u2['email'],'password':''})
    check(request('GET','/api/auth/me')['role']=='User', 'User session')
    request('DELETE', f'/api/users/{u1["id"]}', expected=403)
    request('DELETE', f'/api/projects/{pid}', expected=403)
    status(root, 'InProgress', 403)
    status(child, 'InProgress')
    parent = request('GET',f'/api/tasks/{root["id"]}')
    check(parent['status']=='InProgress' and parent['completedDate'] is None, 'Cascade reopen')
    check(request('GET',f'/api/tasks/{other["id"]}')['status']=='Completed','Sibling unaffected')
    request('POST', '/api/auth/login', {'email':'admin@tracker.test','password':password})
    check(progress(pid)['completedDate'] is None, 'Reopening resets project completion')
    status(child, 'InProgress')
    check(progress(pid)['percentComplete'] == 50, 'Reopening updates weighted progress')
    request('PUT', f'/api/tasks/{other["id"]}', {**other_input, 'weight': 4})
    check(progress(pid)['percentComplete'] == 57.14, 'Changing weight updates progress')
    request('PUT', f'/api/tasks/{root["id"]}', {**root_input, 'parentId': child['id']}, 400)
    request('PUT', f'/api/tasks/{root["id"]}', {**root_input, 'parentId': root['id']}, 400)
    check(request('GET', f'/api/tasks/{root["id"]}')['parentId'] is None, 'Rejected updates must roll back')
    request('POST', '/api/tasks', task_body('cross-project', p2['id'], u2['id'], parent_id=root['id']), 400)
    request('PUT', f'/api/tasks/{root["id"]}', {**root_input, 'projectId': p2['id']}, 400)
    request('DELETE', f'/api/projects/{pid}/members/{u2["id"]}', expected=400)
    request('DELETE', f'/api/users/{u2["id"]}', expected=409)
    request('DELETE', f'/api/tasks/{root["id"]}', expected=409)
    request('DELETE', f'/api/projects/{pid}', expected=409)

    rows = request('GET', f'/api/tasks?projectId={pid}&status=InProgress&executorId={u2["id"]}')
    check([row['id'] for row in rows] == [child['id']], 'Combined task filters')
    check(len(request('GET', f'/api/tasks?projectId={pid}&overdue=true')) == 2, 'Overdue excludes completed')
    summary = next(row for row in request('GET', '/api/reports/projects-summary') if row['projectId'] == pid)
    check(summary['taskCount'] == 3 and summary['ownerName'] == u1['name'], 'Project report joins')
    details = request('GET', f'/api/reports/tasks-details?projectId={pid}')
    check(next(row for row in details if row['taskId'] == child['id'])['executorName'] == u2['name'], 'Executor join')
    check(next(row for row in details if row['taskId'] == other['id'])['executorName'] is None, 'Optional executor')
    member_rows = request('GET', f'/api/reports/project-members?projectId={pid}')
    check(next(row for row in member_rows if row['userId'] == u3['id'])['assignedTaskCount'] == 0, 'Member without tasks')
    overdue = request('GET', '/api/reports/overdue-tasks')
    check(any(row['taskId'] == child['id'] and row['daysOverdue'] == 2 for row in overdue), 'Overdue report')
    hierarchy = request('GET', f'/api/reports/task-hierarchy?projectId={pid}')
    check(len(hierarchy) == 2 and all(row['parentId'] == root['id'] for row in hierarchy), 'Self join report')
    request('GET', '/api/reports/overdue-tasks?asOf=wrong', expected=400)

    # Владелец управляет проектом без прав администратора.
    request('POST', '/api/auth/login', {'email':u1['email'],'password':''})
    leaf = request('POST', '/api/tasks', task_body('leaf', pid, u1['id'], u2['id'], child['id']), 201)
    status(leaf, 'InProgress')
    for item in [leaf, child, root]:
        status(item, 'Completed')
    request('POST', '/api/auth/login', {'email':u2['email'],'password':''})
    status(leaf, 'InProgress')
    for item in [leaf, child, root]:
        updated = request('GET', f'/api/tasks/{item["id"]}')
        check(updated['status']=='InProgress' and updated['completedDate'] is None, 'Three-level reopen')
    check(progress(pid)['percentComplete']==50, 'Sibling remains completed')
    request('POST', '/api/auth/login', {'email':'admin@tracker.test','password':password})
    request('DELETE', f'/api/tasks/{leaf["id"]}', expected=204)

    # Удаляем только созданные этим запуском записи, от детей к родителям.
    for item in [child, other, root]:
        request('DELETE', f'/api/tasks/{item["id"]}', expected=204)
        request('GET', f'/api/tasks/{item["id"]}', expected=404)
    empty = progress(pid)
    check(empty['percentComplete'] == 0 and empty['completedDate'] is None, 'Deleting all tasks resets progress')
    request('DELETE', f'/api/projects/{pid}/members/{u3["id"]}', expected=204)
    for item in [p1, p2]:
        request('DELETE', f'/api/projects/{item["id"]}', expected=204)
        request('GET', f'/api/projects/{item["id"]}', expected=404)
    for item in [u1, u2, u3, outsider]:
        request('DELETE', f'/api/users/{item["id"]}', expected=204)
        request('GET', f'/api/users/{item["id"]}', expected=404)
    print(f'PASS: {checks} HTTP and business-rule checks. Test data removed.')


if __name__ == '__main__':
    main()
