"""Retry, stale branch and token-boundary checks. No network access."""
from pathlib import Path
import unittest
import propose


class ProposalTests(unittest.TestCase):
    head = "1"*40
    base = "2"*40
    branch = "sync/localization-"+head[:16]

    def setUp(self):
        self.calls = []
        self.state = {"git/ref/heads/main": {"object":{"sha":self.base}},
                      "git/ref/heads/"+self.branch: {"object":{"sha":self.head}},
                      "pulls?state=all&base=main&head=transbot:"+self.branch: [],
                      "pulls?state=open&base=main&per_page=100": []}

    def api(self, path, **fields):
        if fields:
            self.calls.append((path,fields))
            if len(self.calls)==1 and getattr(self,"fail_once",False):
                raise OSError("request interrupted")
            self.state["pulls?state=all&base=main&head=transbot:"+self.branch]=[
                {"state":"open","html_url":"proposal"}]
            return {"html_url":"proposal"}
        return self.state[path]

    def submit(self,branch=None):
        return propose.open_proposal(self.base,self.head,branch or self.branch,self.api)

    def test_retry_and_idempotency(self):
        self.fail_once=True
        with self.assertRaises(OSError):
            self.submit()
        self.assertEqual("proposal",self.submit())
        self.assertEqual("proposal",self.submit())
        self.assertEqual(len(self.calls),2)
        path,fields = self.calls[-1]
        self.assertEqual((path,fields["base"],fields["head"]),("pulls","main",self.branch))
        self.assertEqual(set(fields),{"title","body","head","base"})

    def test_closed_and_stale(self):
        for key in ["git/ref/heads/main","git/ref/heads/"+self.branch]:
            with self.subTest(ref=key):
                prior=self.state[key]
                self.state[key]={"object":{"sha":"3"*40}}
                with self.assertRaises(ValueError):
                    self.submit()
                self.state[key]=prior
        with self.assertRaises(ValueError):
            self.submit("main")
        self.state["pulls?state=all&base=main&head=transbot:"+self.branch]=[
            {"state":"closed","html_url":"closed"}]
        with self.assertRaisesRegex(ValueError,"closed"):
            self.submit()
        self.assertFalse(self.calls)

    def test_other_open_proposal(self):
        self.state["pulls?state=open&base=main&per_page=100"]=[
            {"head":{"ref":"sync/localization-previous","repo":{"full_name":propose.REPO}}}]
        with self.assertRaisesRegex(ValueError,"open proposal"):
            self.submit()
        self.assertFalse(self.calls)

    def test_permissions_and_trusted_code(self):
        workflow=(Path(__file__).resolve().parents[1]/".github/workflows/catalogue.yml").read_text(encoding="utf8")
        verify,write=workflow.split("  propose:\n")
        for expected in ("--sync-base","fetch-depth: 2","git diff-tree","test_catalogue.py","test_propose.py"):
            self.assertIn(expected,verify)
        self.assertNotIn("write",verify)
        self.assertIn("ref: $"+ "{{ needs.verify.outputs.base }}",write)
        self.assertIn("tests/propose.py",write)
        self.assertEqual(workflow.count("pull-requests: write"),1)
        self.assertNotIn("pull_request_target",workflow)
        self.assertNotIn("contents: write",workflow)


if __name__=="__main__":
    unittest.main()
