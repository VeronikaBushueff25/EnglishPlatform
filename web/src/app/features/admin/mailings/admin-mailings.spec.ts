import { insertMarkup } from './admin-mailings';

describe('mail constructor markup', () => {
  it('wraps the selection or inserts a sample', () => {
    expect(insertMarkup('Привет мир', 7, 10, 'bold').text).toBe('Привет **мир**');
    expect(insertMarkup('', 0, 0, 'link').text).toBe('[текст ссылки](https://owlish.ru)');
    expect(insertMarkup('раз\nдва', 0, 7, 'list').text).toBe('- раз\n- два');
  });

  it('puts the cursor after the inserted piece', () => {
    expect(insertMarkup('ab', 1, 1, 'bold').cursor).toBe(1 + '**жирный текст**'.length);
  });
});
