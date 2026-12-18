import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { SignInComponent } from './sign-in.component';

describe('SignInComponent', () => {
  afterEach(() => history.replaceState(null, ''));

  async function create(): Promise<ComponentFixture<SignInComponent>> {
    await TestBed.configureTestingModule({
      imports: [SignInComponent],
      providers: [provideRouter([])],
    }).compileComponents();

    const fixture = TestBed.createComponent(SignInComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture;
  }

  function root(fixture: ComponentFixture<SignInComponent>): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  it('shows the notice and fills the username after registering', async () => {
    history.replaceState({ registered: true, userName: 'pat' }, '');

    const fixture = await create();

    expect(root(fixture).querySelector('[data-notice]')?.textContent?.trim()).toBe(
      'Account created. Sign in.',
    );
    expect(root(fixture).querySelector<HTMLInputElement>('input[name="username"]')!.value).toBe(
      'pat',
    );
  });

  it('clears registration keys from history state while preserving other keys', async () => {
    history.replaceState({ registered: true, userName: 'pat', navigationId: 1 }, '');

    await create();

    expect(history.state.registered).toBeUndefined();
    expect(history.state.userName).toBeUndefined();
    expect(history.state.navigationId).toBe(1);
  });

  it('shows no notice without registration state', async () => {
    const fixture = await create();

    expect(root(fixture).querySelector('[data-notice]')).toBeNull();
    expect(root(fixture).querySelector<HTMLInputElement>('input[name="username"]')!.value).toBe('');
  });

  it('links to the register page', async () => {
    const fixture = await create();

    const link = root(fixture).querySelector<HTMLAnchorElement>('a[href="/register"]');
    expect(link?.textContent?.trim()).toBe('Create an account');
  });
});
