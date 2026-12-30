"""Create at most one proposal. This is run from the verified main commit."""
import json
import os
import re
import subprocess

REPO = "transbot/Melvor2Aurora-Localization"
PREFIX = "sync/localization-"


def api(path, **fields):
    args = ["gh", "api", "repos/"+REPO+"/"+path]
    for key,value in fields.items():
        args.extend(["-f", key+"="+value])
    return json.loads(subprocess.check_output(args))


def open_proposal(base, head, branch, request=api):
    if not all(re.fullmatch("[0-9a-f]{40}", value) for value in [base,head]) or branch != PREFIX+head[:16]:
        raise ValueError("invalid proposal reference")
    previous = request("pulls?state=all&base=main&head=transbot:"+branch)
    if previous and previous[0]["state"] != "open":
        raise ValueError("proposal closed, review its disposition before retrying / 提案已关闭，请先核实原因")
    listing = "pulls?state=open&base=main&per_page=100"
    page = 1
    while True:
        others = request(listing if page == 1 else listing + "&page=" + str(page))
        if any((pr["head"]["repo"] or {}).get("full_name")==REPO
               and pr["head"]["ref"].startswith(PREFIX) and pr["head"]["ref"]!=branch
               for pr in others):
            raise ValueError("check for another open proposal before retrying / 请先处理其他待审提案")
        if len(others) < 100:
            break
        page += 1
    for ref,sha in [("main",base),(branch,head)]:
        if request("git/ref/heads/"+ref)["object"]["sha"] != sha:
            raise ValueError("stale proposal, review the latest changes / 分支已更新，请重新核对")
    if previous:
        return previous[0]["html_url"]
    return request("pulls", base="main",head=branch,
                   title="Refresh language resources / 更新语言资源",
                   body="Review the translations and catalogue checks before merging. 合并前请核对译文和资源检查结果。")["html_url"]


if __name__ == "__main__":
    if os.environ["GITHUB_REPOSITORY"] != REPO or os.environ["GITHUB_EVENT_NAME"] != "push":
        raise ValueError("unexpected event")
    print(open_proposal(os.environ["BASE"], os.environ["GITHUB_SHA"], os.environ["GITHUB_REF_NAME"]))
